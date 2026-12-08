using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace EquipmentBorrowing.Desktop.ViewModels;

public partial class MainWindowViewModel : ObservableObject
{
    private readonly EquipmentViewModel _equipmentViewModel;
    private readonly BorrowingsViewModel _borrowingsViewModel;
    private readonly StudentsViewModel _studentsViewModel;
    private readonly EquipmentManagementViewModel _equipmentManagementViewModel;

    [ObservableProperty] private ObservableObject _currentView;
    [ObservableProperty] private string _startupErrorMessage = string.Empty;

    public MainWindowViewModel(
        EquipmentViewModel equipmentViewModel,
        BorrowingsViewModel borrowingsViewModel,
        StudentsViewModel studentsViewModel,
        EquipmentManagementViewModel equipmentManagementViewModel)
    {
        _equipmentViewModel = equipmentViewModel;
        _borrowingsViewModel = borrowingsViewModel;
        _studentsViewModel = studentsViewModel;
        _equipmentManagementViewModel = equipmentManagementViewModel;
        _currentView = equipmentViewModel;

        _ = InitializeAndLoadAsync();
    }

    [RelayCommand]
    private async Task InitializeAndLoadAsync()
    {
        await _equipmentViewModel.LoadAsync();
        StartupErrorMessage = _equipmentViewModel.IsSuccess ? string.Empty : _equipmentViewModel.StatusMessage;
    }

    [RelayCommand]
    private async Task NavigateToEquipmentAsync()
    {
        CurrentView = _equipmentViewModel;
        await _equipmentViewModel.LoadAsync();
        StartupErrorMessage = _equipmentViewModel.IsSuccess ? string.Empty : _equipmentViewModel.StatusMessage;
    }

    [RelayCommand]
    private async Task NavigateToBorrowingsAsync()
    {
        CurrentView = _borrowingsViewModel;
        await _borrowingsViewModel.LoadAsync();
        StartupErrorMessage = _borrowingsViewModel.IsSuccess ? string.Empty : _borrowingsViewModel.StatusMessage;
    }

    [RelayCommand]
    private async Task NavigateToStudentsAsync()
    {
        CurrentView = _studentsViewModel;
        await _studentsViewModel.LoadAsync();
        StartupErrorMessage = _studentsViewModel.IsSuccess ? string.Empty : _studentsViewModel.StatusMessage;
    }

    [RelayCommand]
    private async Task NavigateToEquipmentManagementAsync()
    {
        CurrentView = _equipmentManagementViewModel;
        await _equipmentManagementViewModel.LoadAsync();
        StartupErrorMessage = _equipmentManagementViewModel.IsSuccess ? string.Empty : _equipmentManagementViewModel.StatusMessage;
    }
}