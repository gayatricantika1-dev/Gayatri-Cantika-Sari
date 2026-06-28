using SQLite;
using System;

namespace BreatheGuard.Models;

public class LoginHistory
{
    [PrimaryKey, AutoIncrement]
    public int Id { get; set; }
    public DateTime Tanggal { get; set; }
    public string Username { get; set; }
    public string PhotoPath { get; set; }
}
