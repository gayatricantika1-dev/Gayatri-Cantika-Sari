using BreatheGuard.Services;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Maui.Controls;
using System;

namespace BreatheGuard.files;

public partial class HistoryPage : ContentPage
{
    private DatabaseService _dbService = new DatabaseService();
    private string _currentRole;

    public HistoryPage(string role)
    {
        InitializeComponent();
        _currentRole = role;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await LoadData();
        await LoadLoginHistory();
    }

    private async Task LoadData()
    {
        var history = await _dbService.GetHistoryAsync();
        
        // Filter: Admin dan Operator bisa melihat semua data, Pengguna Umum hanya melihat data miliknya (atau bisa disesuaikan)
        if (_currentRole == "Pengguna Umum")
        {
            history = history.FindAll(x => x.Role == "Pengguna Umum");
        }
        else if (_currentRole == "Operator")
        {
            // Misalnya operator hanya melihat data Pengguna Umum dan Operator (Bukan Admin)
            history = history.FindAll(x => x.Role != "Admin");
        }

        HistoryList.ItemsSource = history;
    }

    private async Task LoadLoginHistory()
    {
        var loginHistory = await _dbService.GetLoginHistoryAsync();
        
        if (_currentRole == "Pengguna Umum")
        {
            loginHistory = loginHistory.FindAll(x => x.Username == "umum");
        }
        else if (_currentRole == "Operator")
        {
            loginHistory = loginHistory.FindAll(x => x.Username != "admin");
        }

        LoginHistoryList.ItemsSource = loginHistory;
    }

    private void OnDataNlpClicked(object sender, EventArgs e)
    {
        HistoryList.IsVisible = true;
        LoginHistoryList.IsVisible = false;
    }

    private void OnDataFotoClicked(object sender, EventArgs e)
    {
        HistoryList.IsVisible = false;
        LoginHistoryList.IsVisible = true;
    }
}

