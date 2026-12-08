using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EquipmentBorrowing.Desktop.Services;
using EquipmentBorrowing.Domain;

namespace EquipmentBorrowing.Desktop.ViewModels;

public partial class BorrowingsViewModel : ObservableObject
{
    private readonly EquipmentBorrowingApiClient _apiClient;
    private CancellationTokenSource? _loadCts;
    private IReadOnlyList<BorrowingDisplayItem> _allFetchedBorrowings = Array.Empty<BorrowingDisplayItem>();
    private bool _isUpdatingStudents;

    public ObservableCollection<Student> Students { get; } = new();
    public ObservableCollection<BorrowingDisplayItem> Borrowings { get; } = new();

    [ObservableProperty] private Student? _selectedStudent;
    [ObservableProperty] private BorrowingDisplayItem? _selectedBorrowing;
    [ObservableProperty] private string _searchText = string.Empty;
    [ObservableProperty] private int _statusFilterIndex; // 0 = Active, 1 = Returned, 2 = All
    [ObservableProperty] private int _sortFieldIndex;    // 0 = Checkout Date, 1 = Expected Return Date
    [ObservableProperty] private bool _sortAscending;
    [ObservableProperty] private bool _isLoading;
    [ObservableProperty] private string _emptyMessage = string.Empty;
    [ObservableProperty] private string _statusMessage = string.Empty;
    [ObservableProperty] private bool _isSuccess;

    public BorrowingsViewModel(EquipmentBorrowingApiClient apiClient)
    {
        _apiClient = apiClient;
    }

    partial void OnSelectedStudentChanged(Student? value)
    {
        if (_isUpdatingStudents)
            return;

        SelectedBorrowing = null;
        ApplyStudentFilter();
    }

    partial void OnStatusFilterIndexChanged(int value) => _ = LoadAsync();
    partial void OnSortFieldIndexChanged(int value) => _ = LoadAsync();
    partial void OnSortAscendingChanged(bool value) => _ = LoadAsync();

    [RelayCommand]
    public async Task LoadAsync()
    {
        _loadCts?.Cancel();
        _loadCts?.Dispose();
        _loadCts = new CancellationTokenSource();
        var token = _loadCts.Token;

        IsLoading = true;
        EmptyMessage = string.Empty;

        try
        {
            var selectedStudentId = SelectedStudent?.Id;
            var students = await _apiClient.GetStudentsAsync(null, token);

            if (token.IsCancellationRequested)
                return;

            _isUpdatingStudents = true;
            try
            {
                Students.Clear();
                foreach (var s in students)
                    Students.Add(s);

                SelectedStudent = selectedStudentId.HasValue
                    ? Students.FirstOrDefault(s => s.Id == selectedStudentId.Value)
                    : null;
            }
            finally
            {
                _isUpdatingStudents = false;
            }

            var status = StatusFilterIndex switch
            {
                0 => "Active",
                1 => "Returned",
                _ => "All"
            };

            var sort = SortFieldIndex == 1 ? "expectedReturnDate" : "borrowedDate";
            var direction = SortAscending ? "asc" : "desc";

            _allFetchedBorrowings = await _apiClient.GetBorrowingsAsync(
                SearchText,
                status,
                sort,
                direction,
                token);

            if (token.IsCancellationRequested)
                return;

            ApplyStudentFilter();

            if (StatusMessage.StartsWith("API unreachable", StringComparison.OrdinalIgnoreCase) ||
                StatusMessage.StartsWith("Server error (HTTP 500)", StringComparison.OrdinalIgnoreCase))
            {
                StatusMessage = string.Empty;
            }
            IsSuccess = true;
        }
        catch (OperationCanceledException)
        {
            // Superseded by a newer query.
        }
        catch (ApiClientException ex)
        {
            _allFetchedBorrowings = Array.Empty<BorrowingDisplayItem>();
            Borrowings.Clear();
            IsSuccess = false;
            StatusMessage = ex.Message;
        }
        finally
        {
            if (!token.IsCancellationRequested)
                IsLoading = false;
        }
    }

    private void ApplyStudentFilter()
    {
        var previousBorrowingId = SelectedBorrowing?.BorrowingId;

        var filteredRecords = SelectedStudent is null
            ? _allFetchedBorrowings
            : _allFetchedBorrowings.Where(b => string.Equals(
                b.StudentNumber,
                SelectedStudent.StudentNumber,
                StringComparison.OrdinalIgnoreCase)).ToList();

        Borrowings.Clear();
        foreach (var b in filteredRecords)
            Borrowings.Add(b);

        if (previousBorrowingId.HasValue)
            SelectedBorrowing = Borrowings.FirstOrDefault(b => b.BorrowingId == previousBorrowingId.Value);

        EmptyMessage = Borrowings.Count == 0
            ? (SelectedStudent is null
                ? "No borrowing records match the current criteria."
                : $"No matching borrowing records found for {SelectedStudent.Name}.")
            : string.Empty;
    }

    [RelayCommand]
    private void ClearSelectedStudent()
    {
        SelectedStudent = null;
    }

    [RelayCommand]
    private async Task ClearFiltersAsync()
    {
        SearchText = string.Empty;
        _isUpdatingStudents = true;
        try
        {
            SelectedStudent = null;
        }
        finally
        {
            _isUpdatingStudents = false;
        }
        StatusFilterIndex = 0;
        SortFieldIndex = 0;
        SortAscending = false;
        await LoadAsync();
    }

    [RelayCommand]
    private async Task ReturnAsync()
    {
        if (SelectedBorrowing is null)
        {
            StatusMessage = "Please select an active borrowing to return.";
            IsSuccess = false;
            return;
        }

        IsLoading = true;
        try
        {
            var result = await _apiClient.ReturnBorrowingAsync(SelectedBorrowing.BorrowingId);
            if (result.Success)
            {
                await LoadAsync();
                IsSuccess = true;
                StatusMessage = result.Message;
            }
            else
            {
                IsSuccess = false;
                StatusMessage = result.Message;
            }
        }
        finally
        {
            IsLoading = false;
        }
    }
}