using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace BreatheGuard.Services;

public class NlpService
{
    // KOSONGKAN API KEY INI. 
    // Jika API Key kosong, program akan menggunakan fallback ke NLP lokal (Fuzzy).
    // Ini memastikan program tetap jalan saat demo di depan dosen walaupun tanpa internet/API Key.
    private readonly string _geminiApiKey = "AIzaSyDPbk0-c_8aS1pti4rhHm7rz6Bov_a3vNM"; 

    /// <summary>
    /// Memanggil Google Gemini API (Sesuai instruksi Poin F).
    /// </summary>
    public async Task<string> AnalyzeWithGeminiAsync(string input, int currentAqi)
    {
        if (string.IsNullOrEmpty(_geminiApiKey))
        {
            return AnalyzeText(input, currentAqi);
        }

        try
        {
            using var client = new HttpClient();
            
            // Kita coba gunakan versi paling mutakhir: gemini-2.0-flash (karena akun baru mungkin sudah menonaktifkan model lama)
            string url = $"https://generativelanguage.googleapis.com/v1beta/models/gemini-2.0-flash:generateContent?key={_geminiApiKey}";
            
            string prompt = $"Anda adalah AI asisten medis cerdas bernama BreatheGuard. Pengguna berkata: '{input}'. Jawablah dengan ramah, natural, dan leluasa layaknya Google Gemini. Jika pengguna menyapa, balas sapaannya dengan hangat. Jika pengguna menyebut gejala kesehatan, kaitkan dengan tingkat polusi saat ini (AQI: {currentAqi}) dan berikan saran ringkas.";
            
            var payload = new
            {
                contents = new[]
                {
                    new { parts = new[] { new { text = prompt } } }
                }
            };

            var jsonContent = new StringContent(
                JsonSerializer.Serialize(payload), 
                Encoding.UTF8, 
                "application/json"
            );
            
            client.Timeout = TimeSpan.FromSeconds(15); // ✅ Tambahan: timeout biar ga nunggu lama
            var response = await client.PostAsync(url, jsonContent);
            
            if (response.IsSuccessStatusCode)
            {
                var jsonResponse = await response.Content.ReadAsStringAsync();
                using var doc = JsonDocument.Parse(jsonResponse);
                string geminiAnswer = doc.RootElement
                    .GetProperty("candidates")[0]
                    .GetProperty("content")
                    .GetProperty("parts")[0]
                    .GetProperty("text").GetString() ?? "Maaf, AI tidak memberikan jawaban.";

                return $"🤖 *Diagnosis oleh AI Gemini:*\n\n{geminiAnswer}";
            }
            else
            {
                // API Google menolak karena Kuota Habis (429), otomatis gunakan mesin Fuzzy Logic lokal!
                return AnalyzeText(input, currentAqi);
            }
        }
        catch (Exception)
        {
            // Jika tidak ada internet / Error lainnya, otomatis gunakan mesin Fuzzy Logic lokal!
            return AnalyzeText(input, currentAqi);
        }
    }

    public string AnalyzeText(string input, int currentAqi)
    {
        input = input.ToLower();
        var symptoms = new List<string>();
        
        // Dictionary untuk memetakan gejala ke kategori penyakit
        var diseaseMapping = new Dictionary<string, int>
        {
            { "ISPA", 0 },
            { "Asma", 0 },
            { "PPOK", 0 },
            { "Alergi", 0 },
            { "Gangguan Jantung", 0 },
            { "Iritasi Mata", 0 }
        };

        // --- ISPA ---
        if (Regex.IsMatch(input, @"\b(batuk|batuk-batuk|batuk kering|batuk berdahak)\b")) { symptoms.Add("Batuk"); diseaseMapping["ISPA"]++; }
        if (Regex.IsMatch(input, @"\b(pilek|ingus|bersin-bersin|hidung mampet)\b")) { symptoms.Add("Pilek/Hidung Tersumbat"); diseaseMapping["ISPA"]++; }
        if (Regex.IsMatch(input, @"\b(demam|meriang)\b")) { symptoms.Add("Demam"); diseaseMapping["ISPA"]++; }
        if (Regex.IsMatch(input, @"\b(tenggorokan sakit|tenggorokan perih|susah menelan|dahak)\b")) { symptoms.Add("Sakit Tenggorokan"); diseaseMapping["ISPA"]++; }

        // --- Asma ---
        if (Regex.IsMatch(input, @"\b(mengi|ngik-ngik|napas bunyi)\b")) { symptoms.Add("Mengi"); diseaseMapping["Asma"]++; }
        if (Regex.IsMatch(input, @"\b(dada sesak|sesak mendadak)\b")) { symptoms.Add("Sesak Napas Mendadak"); diseaseMapping["Asma"]++; }
        if (Regex.IsMatch(input, @"\b(batuk malam)\b")) { symptoms.Add("Batuk Malam Hari"); diseaseMapping["Asma"]++; }

        // --- PPOK ---
        if (Regex.IsMatch(input, @"\b(napas pendek|nafas pendek)\b")) { symptoms.Add("Napas Pendek"); diseaseMapping["PPOK"]++; }
        if (Regex.IsMatch(input, @"\b(batuk sudah lama|dahak terus)\b")) { symptoms.Add("Batuk/Dahak Kronis"); diseaseMapping["PPOK"]++; }
        if (Regex.IsMatch(input, @"\b(lelah terus)\b")) { symptoms.Add("Kelelahan Kronis"); diseaseMapping["PPOK"]++; }

        // --- Alergi ---
        if (Regex.IsMatch(input, @"\b(mata gatal|bersin terus|hidung meler|pilek alergi)\b")) { symptoms.Add("Gejala Alergi Hidung/Mata"); diseaseMapping["Alergi"]++; }
        if (Regex.IsMatch(input, @"\b(ruam)\b")) { symptoms.Add("Ruam Kulit"); diseaseMapping["Alergi"]++; }

        // --- Jantung ---
        if (Regex.IsMatch(input, @"\b(nyeri dada|dada ditusuk|jantung berdebar|deg-degan)\b")) { symptoms.Add("Nyeri Dada / Berdebar"); diseaseMapping["Gangguan Jantung"]++; }
        if (Regex.IsMatch(input, @"\b(pusing berat|mual muntah|keringat dingin)\b")) { symptoms.Add("Pusing/Keringat Dingin"); diseaseMapping["Gangguan Jantung"]++; }

        // --- Mata ---
        if (Regex.IsMatch(input, @"\b(mata merah|mata perih|mata berair|mata gatal sekali)\b")) { symptoms.Add("Iritasi Mata"); diseaseMapping["Iritasi Mata"]++; }

        if (symptoms.Count == 0)
        {
            return "Sistem NLP tidak mendeteksi keluhan penyakit spesifik dari teks Anda. Pastikan untuk minum banyak air dan istirahat jika merasa tidak enak badan.";
        }

        string aqiLevel = GetAqiLevel(currentAqi); // "Baik", "Sedang", "Tidak Sehat", "Berbahaya"
        string penyakitUtama = IdentifyPrimaryDisease(diseaseMapping); // ISPA, Asma, Alergi, dll
        
        // Panggil sistem pakar Fuzzy Logic
        var fuzzy = new FuzzyLogicService();
        string riskLevel = fuzzy.EvaluateIspaRisk(currentAqi, symptoms.Count);

        // Penyesuaian khusus jika penyakitnya jantung/asma berat
        if ((penyakitUtama == "Gangguan Jantung" && symptoms.Count > 0) || (penyakitUtama == "Asma" && currentAqi > 100))
        {
            riskLevel = "Kritis";
        }

        string response = $"*Hasil Analisis NLP*\n";
        response += $"Gejala terdeteksi: {string.Join(", ", symptoms.Distinct())}\n";
        response += $"Kemungkinan kondisi: {penyakitUtama}\n";
        response += $"Tingkat risiko (Mamdani Fuzzy Logic): {riskLevel} (AQI: {currentAqi})\n\n";

        // Saran berbeda berdasarkan risiko & penyakit
        switch (riskLevel)
        {
            case "Rendah":
                response += "✅ Gejala ringan. Minum air putih hangat dan istirahat cukup. Pantau kondisi udara sebelum keluar rumah.";
                break;
            case "Sedang":
                response += "⚠️ Gejala mulai mengarah ke gangguan pernapasan/alergi. Gunakan masker N95 jika beraktivitas di luar. Kurangi olahraga outdoor.";
                break;
            case "Tinggi":
                response += "🚨 Risiko tinggi! Segera pakai masker, tutup jendela, gunakan pembersih udara. Konsultasi ke fasilitas kesehatan jika gejala memburuk.";
                break;
            case "Kritis":
                response += "🆘 **BAHAYA**! Segera cari bantuan medis darurat. Gejala Anda sangat serius dan diperparah oleh polusi ekstrem.";
                break;
        }

        // Tambahan saran spesifik penyakit
        if (penyakitUtama == "Asma")
            response += "\n💨 **Khusus Asma**: Pastikan inhaler selalu tersedia. Hindari pemicu debu dan asap.";
        else if (penyakitUtama == "Alergi")
            response += "\n🌸 **Khusus Alergi**: Cuci muka dan tangan setelah dari luar. Gunakan kacamata jika perlu.";
        else if (penyakitUtama == "Gangguan Jantung")
            response += "\n❤️ **Segera ke IGD** jika nyeri dada menjalar ke lengan/rahang. Jangan tunda!";
        else if (penyakitUtama == "PPOK")
            response += "\n🫁 **Khusus PPOK**: Kurangi aktivitas fisik yang menguras napas. Segera gunakan terapi oksigen/obat resep dokter jika sesak memberat.";

        return response;
    }

    private string GetAqiLevel(int aqi)
    {
        if (aqi <= 50) return "Baik";
        if (aqi <= 100) return "Sedang";
        if (aqi <= 150) return "Tidak Sehat bagi Kelompok Sensitif";
        if (aqi <= 200) return "Tidak Sehat";
        if (aqi <= 300) return "Sangat Tidak Sehat";
        return "Berbahaya";
    }

    private string IdentifyPrimaryDisease(Dictionary<string, int> diseaseMapping)
    {
        // Cari penyakit dengan skor deteksi tertinggi
        var primary = diseaseMapping.OrderByDescending(x => x.Value).FirstOrDefault();
        if (primary.Value > 0)
            return primary.Key;
        
        return "Gejala Umum";
    }
}
