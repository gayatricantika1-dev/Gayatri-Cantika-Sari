using System;

namespace BreatheGuard.Services;

/// <summary>
/// Sistem Pakar berbasis Fuzzy Logic (Logika Samar).
/// Digunakan untuk menentukan tingkat risiko ISPA (Rendah, Sedang, Tinggi, Kritis)
/// dengan menggabungkan dua variabel samar: Kualitas Udara (AQI) dan Jumlah Gejala Keluhan.
/// </summary>
public class FuzzyLogicService
{
    // Fungsi Keanggotaan (Membership Function) menggunakan kurva Trapesium/Segitiga

    // 1. Fuzzifikasi Variabel AQI
    private double FuzzifyAqiRendah(double aqi) => aqi <= 50 ? 1 : (aqi >= 100 ? 0 : (100 - aqi) / 50.0);
    private double FuzzifyAqiSedang(double aqi) => aqi <= 50 || aqi >= 150 ? 0 : (aqi <= 100 ? (aqi - 50) / 50.0 : (150 - aqi) / 50.0);
    private double FuzzifyAqiTinggi(double aqi) => aqi <= 100 ? 0 : (aqi >= 150 ? 1 : (aqi - 100) / 50.0);

    // 2. Fuzzifikasi Variabel Gejala
    private double FuzzifyGejalaSedikit(double gejala) => gejala <= 1 ? 1 : (gejala >= 3 ? 0 : (3 - gejala) / 2.0);
    private double FuzzifyGejalaBanyak(double gejala) => gejala <= 1 ? 0 : (gejala >= 4 ? 1 : (gejala - 1) / 3.0);

    /// <summary>
    /// Proses Evaluasi Fuzzy Inference System (Metode Mamdani-like sederhana)
    /// </summary>
    public string EvaluateIspaRisk(int aqi, int symptomCount)
    {
        // Tahap 1: Fuzzification (Mengubah input tegas menjadi derajat keanggotaan)
        double aqiRendah = FuzzifyAqiRendah(aqi);
        double aqiSedang = FuzzifyAqiSedang(aqi);
        double aqiTinggi = FuzzifyAqiTinggi(aqi);

        double gejalaSedikit = FuzzifyGejalaSedikit(symptomCount);
        double gejalaBanyak = FuzzifyGejalaBanyak(symptomCount);

        // Tahap 2: Rule Base (Aturan IF-THEN) menggunakan operator AND (Min)
        
        // Aturan 1: IF AQI Rendah AND Gejala Sedikit THEN Risiko Rendah
        double ruleRendah = Math.Min(aqiRendah, gejalaSedikit);
        
        // Aturan 2: IF AQI Sedang AND Gejala Sedikit THEN Risiko Sedang
        double ruleSedang1 = Math.Min(aqiSedang, gejalaSedikit);
        // Aturan 3: IF AQI Rendah AND Gejala Banyak THEN Risiko Sedang
        double ruleSedang2 = Math.Min(aqiRendah, gejalaBanyak);
        double aggregateSedang = Math.Max(ruleSedang1, ruleSedang2);
        
        // Aturan 4: IF AQI Sedang AND Gejala Banyak THEN Risiko Tinggi
        double ruleTinggi1 = Math.Min(aqiSedang, gejalaBanyak);
        // Aturan 5: IF AQI Tinggi AND Gejala Sedikit THEN Risiko Tinggi
        double ruleTinggi2 = Math.Min(aqiTinggi, gejalaSedikit);
        double aggregateTinggi = Math.Max(ruleTinggi1, ruleTinggi2);
        
        // Aturan 6: IF AQI Tinggi AND Gejala Banyak THEN Risiko Kritis
        double ruleKritis = Math.Min(aqiTinggi, gejalaBanyak);

        // Tahap 3: Defuzzification (Mencari tingkat risiko dominan / Max)
        double maxDegree = Math.Max(Math.Max(ruleRendah, aggregateSedang), Math.Max(aggregateTinggi, ruleKritis));

        if (maxDegree == ruleKritis && maxDegree > 0) return "Kritis";
        if (maxDegree == aggregateTinggi && maxDegree > 0) return "Tinggi";
        if (maxDegree == aggregateSedang && maxDegree > 0) return "Sedang";
        
        return "Rendah";
    }
}
