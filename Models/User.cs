using SQLite;

namespace BreatheGuard.Models;

public class User
{
    [PrimaryKey, AutoIncrement]
    public int Id { get; set; }
    
    [Unique]
    public string Username { get; set; }
    
    public string Password { get; set; }
    
    // Role bisa berupa "Admin", "Operator", atau "Umum"
    public string Role { get; set; }
}
