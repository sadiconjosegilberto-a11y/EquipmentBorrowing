using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EquipmentBorrowing.Desktop.Services;
using EquipmentBorrowing.Domain;

namespace EquipmentBorrowing.Desktop.ViewModels;

public partial class EquipmentViewModel : ObservableObject
{
    private readonly EquipmentBorrowingApiClient _apiClient;
    private CancellationTokenSource? _loadCts;

    public ObservableCollection<Equipment> EquipmentItems { get; } = new();
    public ObservableCollection<Student> Students { get; } = new();
    public ObservableCollection<Equipment> CheckoutCart { get; } = new();

    [ObservableProperty] private Equipment? _selectedEquipment;
    [ObservableProperty] private Equipment? _selectedCartItem;
    [ObservableProperty] private Student? _selectedStudent;
    [ObservableProperty] private DateTime? _expectedReturnDate = DateTime.Today.AddDays(7);
    [ObservableProperty] private bool _showAvailableOnly;
    [ObservableProperty] private bool _isLoading;
    [ObservableProperty] private string _emptyMessage = string.Empty;
    [ObservableProperty] private string _statusMessage = string.Empty;
    [ObservableProperty] private bool _isSuccess;

    public EquipmentViewModel(EquipmentBorrowingApiClient apiClient)
    {
        _apiClient = apiClient;
    }

    partial void OnShowAvailableOnlyChanged(bool value) => _ = LoadAsync();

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
            var equipment = await _apiClient.GetEquipmentAsync(ShowAvailableOnly, token);
            var students = await _apiClient.GetStudentsAsync(null, token);

            if (token.IsCancellationRequested)
                return;

            EquipmentItems.Clear();
            foreach (var e in equipment) EquipmentItems.Add(e);

            var previousStudentId = SelectedStudent?.Id;
            Students.Clear();
            foreach (var s in students) Students.Add(s);
            if (previousStudentId.HasValue)
                SelectedStudent = Students.FirstOrDefault(s => s.Id == previousStudentId.Value);

            EmptyMessage = EquipmentItems.Count == 0
                ? (ShowAvailableOnly ? "No equipment items are currently available." : "No equipment registered in the catalog.")
                : string.Empty;

            if (StatusMessage.StartsWith("API unreachable", StringComparison.OrdinalIgnoreCase) ||
                StatusMessage.StartsWith("Server error (HTTP 500)", StringComparison.OrdinalIgnoreCase))
            {
                StatusMessage = string.Empty;
            }
            IsSuccess = true;
        }
        catch (OperationCanceledException)
        {
            // Superseded by a newer load request.
        }
        catch (ApiClientException ex)
        {
            EquipmentItems.Clear();
            IsSuccess = false;
            StatusMessage = ex.Message;
        }
        finally
        {
            if (!token.IsCancellationRequested)
                IsLoading = false;
        }
    }

    [RelayCommand]
    private void AddToCheckout()
    {
        if (SelectedEquipment is null)
        {
            StatusMessage = "Select an equipment item to add to multi-item checkout.";
            IsSuccess = false;
            return;
        }

        if (CheckoutCart.Any(e => e.Id == SelectedEquipment.Id))
        {
            StatusMessage = $"'{SelectedEquipment.Name}' is already in the checkout list.";
            IsSuccess = false;
            return;
        }

        CheckoutCart.Add(SelectedEquipment);
        StatusMessage = $"Added '{SelectedEquipment.Name}' to multi-item checkout ({CheckoutCart.Count} item(s)).";
        IsSuccess = true;
    }

    [RelayCommand]
    private void RemoveFromCheckout()
    {
        if (SelectedCartItem is null) return;
        CheckoutCart.Remove(SelectedCartItem);
    }

    [RelayCommand]
    private void ClearCheckout() => CheckoutCart.Clear();

    [RelayCommand]
    private async Task BorrowAsync()
    {
        if (SelectedStudent is null)
        {
            StatusMessage = "Please select a student.";
            IsSuccess = false;
            return;
        }

        if (SelectedEquipment is null)
        {
            StatusMessage = "Please select an equipment item.";
            IsSuccess = false;
            return;
        }

        if (ExpectedReturnDate is null || ExpectedReturnDate.Value.Date <= DateTime.Today)
        {
            StatusMessage = "Expected return date must be later than today.";
            IsSuccess = false;
            return;
        }

        IsLoading = true;
        try
        {
            var result = await _apiClient.CreateBorrowingAsync(
                SelectedStudent.Id,
                SelectedEquipment.Id,
                ExpectedReturnDate.Value);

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

    [RelayCommand]
    private async Task CheckoutMultipleAsync()
    {
        if (SelectedStudent is null)
        {
            StatusMessage = "Please select a student.";
            IsSuccess = false;
            return;
        }

        if (ExpectedReturnDate is null || ExpectedReturnDate.Value.Date <= DateTime.Today)
        {
            StatusMessage = "Expected return date must be later than today.";
            IsSuccess = false;
            return;
        }

        IsLoading = true;
        try
        {
            var ids = CheckoutCart.Select(e => e.Id).ToList();
            var result = await _apiClient.CreateCheckoutAsync(
                SelectedStudent.Id,
                ids,
                ExpectedReturnDate.Value);

            if (result.Success)
            {
                CheckoutCart.Clear();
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