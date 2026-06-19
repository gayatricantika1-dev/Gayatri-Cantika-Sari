using SQLite;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

namespace BreatheGuard.Services;

// Tabel Database untuk menyimpan Log Hasil NLP
public class NlpDiagnosisLog
{
    [PrimaryKey, AutoIncrement]
    public int Id { get; set; }
    public DateTime Tanggal { get; set; }
    public string Keluhan { get; set; }
    public int AqiSaatIni { get; set; }
    public string TingkatRisiko { get; set; }
    public string SaranAi { get; set; }
}

public class DatabaseService
{
    private SQLiteAsyncConnection _db;

    public DatabaseService()
    {
        // Jangan panggil Init() di sini karena constructor tidak bisa di-await
    }

    private async Task Init()
    {
        if (_db != null) return;

        // Tentukan lokasi file database lokal (.db3)
        var databasePath = Path.Combine(FileSystem.AppDataDirectory, "BreatheGuard.db3");
        _db = new SQLiteAsyncConnection(databasePath);

        // Buat tabel jika belum ada
        await _db.CreateTableAsync<NlpDiagnosisLog>();
    }

    // Fungsi untuk Menyimpan Data (Create)
    public async Task SaveDiagnosisAsync(NlpDiagnosisLog log)
    {
        await Init(); // Pastikan database siap sebelum insert
        await _db.InsertAsync(log);
    }

    // Fungsi untuk Membaca Data (Read)
    public async Task<List<NlpDiagnosisLog>> GetHistoryAsync()
    {
        await Init();
        return await _db.Table<NlpDiagnosisLog>().OrderByDescending(x => x.Tanggal).ToListAsync();
    }
}
