using SQLite;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using BreatheGuard.Models;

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
    
    // Membedakan tipe pengguna di database
    public string Role { get; set; }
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
        await _db.CreateTableAsync<User>();
        await _db.CreateTableAsync<LoginHistory>();

        // Seed default users if empty
        if (await _db.Table<User>().CountAsync() == 0)
        {
            await _db.InsertAllAsync(new List<User>
            {
                new User { Username = "admin", Password = "password", Role = "Admin" },
                new User { Username = "operator", Password = "password", Role = "Operator" },
                new User { Username = "umum", Password = "password", Role = "Umum" }
            });
        }
    }

    // Fungsi untuk User
    public async Task<User> AuthenticateUserAsync(string username, string password)
    {
        await Init();
        return await _db.Table<User>().Where(u => u.Username == username && u.Password == password).FirstOrDefaultAsync();
    }

    public async Task<List<User>> GetAllUsersAsync()
    {
        await Init();
        return await _db.Table<User>().ToListAsync();
    }

    // Fungsi untuk Login History
    public async Task SaveLoginHistoryAsync(LoginHistory history)
    {
        await Init();
        await _db.InsertAsync(history);
    }

    public async Task<List<LoginHistory>> GetLoginHistoryAsync()
    {
        await Init();
        return await _db.Table<LoginHistory>().OrderByDescending(x => x.Tanggal).ToListAsync();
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
