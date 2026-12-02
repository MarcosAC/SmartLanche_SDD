using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using SmartLanche.Application.DTOs;
using SmartLanche.Application.Interfaces;
using SmartLanche.Presentation.Commands;
using SmartLanche.Presentation.Services;

namespace SmartLanche.Presentation.ViewModels.Payments;

public sealed class DebtorsViewModel : INotifyPropertyChanged
{
    private readonly ICustomerService _customerService;
    private readonly IPendingPaymentService _pendingPaymentService;
    private readonly IToastNotificationService _toastService;

    private ObservableCollection<DebtorDto> _debtors = [];
    private bool _isLoading;
    private decimal _totalDebt;

    public DebtorsViewModel(
        ICustomerService customerService,
        IPendingPaymentService pendingPaymentService,
        IToastNotificationService toastService)
    {
        _customerService = customerService ?? throw new ArgumentNullException(nameof(customerService));
        _pendingPaymentService = pendingPaymentService ?? throw new ArgumentNullException(nameof(pendingPaymentService));
        _toastService = toastService ?? throw new ArgumentNullException(nameof(toastService));

        LoadCommand = new RelayCommand(async _ => await LoadAsync(), _ => !IsLoading);
        RefreshCommand = new RelayCommand(async _ => await LoadAsync(), _ => !IsLoading);
    }

    public ObservableCollection<DebtorDto> Debtors { get; } = [];

    public ICommand LoadCommand { get; }
    public ICommand RefreshCommand { get; }

    public bool IsLoading
    {
        get => _isLoading;
        private set => SetProperty(ref _isLoading, value);
    }

    public decimal TotalDebt
    {
        get => _totalDebt;
        private set => SetProperty(ref _totalDebt, value);
    }

    public string TotalDebtFormatted => $"${TotalDebt:N2}";

    public int TotalDebtorsCount => Debtors.Count;

    public event PropertyChangedEventHandler? PropertyChanged;

    public async Task LoadAsync()
    {
        if (IsLoading)
        {
            return;
        }

        try
        {
            IsLoading = true;

            var debtors = await _customerService.GetDebtorsAsync();

            Debtors.Clear();
            foreach (var debtor in debtors)
            {
                Debtors.Add(debtor);
            }

            TotalDebt = Debtors.Sum(d => d.DebtBalance);
            OnPropertyChanged(nameof(TotalDebtFormatted));
            OnPropertyChanged(nameof(TotalDebtorsCount));
        }
        catch (Exception ex)
        {
            _toastService.ShowError($"Erro ao carregar relatório de devedores: {ex.Message}");
        }
        finally
        {
            IsLoading = false;
        }
    }

    private void OnPropertyChanged(string propertyName)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    private bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (Equals(field, value))
        {
            return false;
        }

        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

        return true;
    }
}