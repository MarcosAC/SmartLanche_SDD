using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;
using SmartLanche.Application.DTOs;
using SmartLanche.Application.Interfaces;
using SmartLanche.Domain.Enums;
using SmartLanche.Presentation.Commands;
using SmartLanche.Presentation.Services;

namespace SmartLanche.Presentation.ViewModels.Orders;

public sealed class OrderCloseViewModel : INotifyPropertyChanged
{
    private readonly IOrderService _orderService;
    private readonly ICustomerService _customerService;
    private readonly IToastNotificationService _toastService;

    private OrderDto? _order;
    private bool _isLoading;
    private string? _errorMessage;

    private PaymentMethod? _selectedPaymentMethod;
    private decimal? _amountPaid = 0m;
    private int? _installments;
    private string? _paymentNotes;
    private ObservableCollection<CustomerDto> _customers = [];
    private CustomerDto? _selectedCustomer;
    private string _customerSearchText = string.Empty;

    public event Action? RequestClose;
    public event PropertyChangedEventHandler? PropertyChanged;

    public OrderCloseViewModel(
        IOrderService orderService,
        ICustomerService customerService,
        IToastNotificationService toastService)
    {
        _orderService = orderService ?? throw new ArgumentNullException(nameof(orderService));
        _customerService = customerService ?? throw new ArgumentNullException(nameof(customerService));
        _toastService = toastService ?? throw new ArgumentNullException(nameof(toastService));

        CloseCommand = new RelayCommand(_ => RequestClose?.Invoke());
        CloseOrderCommand = new RelayCommand(async _ => await CloseOrderAsync(), _ => CanCloseOrder && !IsLoading);
        CancelOrderCommand = new RelayCommand(async _ => await CancelOrderAsync(), _ => CanCancelOrder && !IsLoading);
    }

    public ICommand CloseCommand { get; }
    public ICommand CloseOrderCommand { get; }
    public ICommand CancelOrderCommand { get; }

    public OrderDto? Order
    {
        get => _order;
        private set => SetProperty(ref _order, value);
    }

    public bool IsLoading
    {
        get => _isLoading;
        private set => SetProperty(ref _isLoading, value);
    }

    public string? ErrorMessage
    {
        get => _errorMessage;
        private set => SetProperty(ref _errorMessage, value);
    }

    // Payment properties
    public PaymentMethod? SelectedPaymentMethod
    {
        get => _selectedPaymentMethod;
        set
        {
            if (SetProperty(ref _selectedPaymentMethod, value))
            {
                UpdatePaymentVisibility();
                UpdateChangeAndInstallmentAmount();
            }
        }
    }

    public decimal? AmountPaid
    {
        get => _amountPaid;
        set
        {
            if (SetProperty(ref _amountPaid, value))
            {
                UpdateChangeAndInstallmentAmount();
            }
        }
    }

    public int? Installments
    {
        get => _installments;
        set
        {
            if (SetProperty(ref _installments, value))
            {
                UpdateChangeAndInstallmentAmount();
            }
        }
    }

    public string? PaymentNotes
    {
        get => _paymentNotes;
        set => SetProperty(ref _paymentNotes, value);
    }

    public int? SelectedCustomerId
    {
        get => SelectedCustomer?.Id;
        set
        {
            if (value.HasValue)
            {
                var customer = Customers.FirstOrDefault(c => c.Id == value.Value);
                if (customer is not null)
                {
                    SelectedCustomer = customer;
                }
            }
            else
            {
                SelectedCustomer = null;
            }
        }
    }

    public ObservableCollection<CustomerDto> Customers => _customers;

    public CustomerDto? SelectedCustomer
    {
        get => _selectedCustomer;
        set
        {
            if (SetProperty(ref _selectedCustomer, value))
            {
                if (value is not null)
                {
                    _customerSearchText = value.Name ?? string.Empty;
                    OnPropertyChanged(nameof(CustomerSearchText));
                }
                OnPropertyChanged(nameof(ShowCustomerSearchResults));
                OnPropertyChanged(nameof(SelectedCustomerId));
            }
        }
    }

    public string CustomerSearchText
    {
        get => _customerSearchText;
        set
        {
            if (SetProperty(ref _customerSearchText, value))
            {
                OnPropertyChanged(nameof(FilteredCustomers));
                OnPropertyChanged(nameof(ShowCustomerSearchResults));
            }
        }
    }

    public IEnumerable<CustomerDto> FilteredCustomers
    {
        get
        {
            if (string.IsNullOrWhiteSpace(_customerSearchText))
                return Customers;

            var search = _customerSearchText.Trim().ToLower();
            return Customers.Where(c =>
                c.Name?.ToLower().Contains(search) == true ||
                c.Phone?.Contains(search) == true ||
                c.Notes?.ToLower().Contains(search) == true);
        }
    }

    public bool ShowCustomerSearchResults => !string.IsNullOrWhiteSpace(_customerSearchText) && FilteredCustomers.Any() && SelectedCustomer is null;

    public PaymentMethod[] PaymentMethods => Enum.GetValues<PaymentMethod>();

    public bool ShowInstallments => SelectedPaymentMethod == PaymentMethod.CreditCard || SelectedPaymentMethod == PaymentMethod.DebitCard;

    public bool ShowChange => SelectedPaymentMethod == PaymentMethod.Cash;

    public bool ShowCustomerSelection => SelectedPaymentMethod == PaymentMethod.OnAccount;

    public decimal Change
    {
        get
        {
            if (Order is null || !AmountPaid.HasValue) return 0;
            return AmountPaid.Value - Order.TotalAmount;
        }
    }

    public decimal InstallmentAmount
    {
        get
        {
            if (Order is null || !Installments.HasValue || Installments.Value <= 0) return 0;
            return Order.TotalAmount / Installments.Value;
        }
    }

    public bool CanCloseOrder => Order is not null
        && (Order.Status == OrderStatus.InPreparation || Order.Status == OrderStatus.Ready)
        && !IsLoading
        && HasValidPaymentInfo();

    public bool CanCancelOrder => Order is not null
        && (Order.Status == OrderStatus.InPreparation || Order.Status == OrderStatus.Ready)
        && !IsLoading;

    public async Task InitializeAsync(int orderId)
    {
        try
        {
            IsLoading = true;
            ErrorMessage = null;

            Order = await _orderService.GetByIdAsync(orderId);

            if (Order is null)
            {
                ErrorMessage = "Pedido não encontrado.";
                return;
            }

            // Load customers for Fiado payment
            await LoadCustomersAsync();

            UpdateCommandStates();
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
            // Log to file
            try
            {
                var logPath = System.IO.Path.Combine(AppContext.BaseDirectory, "error.log");
                var logMsg = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} - OrderCloseViewModel.InitializeAsync ERROR (OrderId={orderId}):\n{ex}\n\n";
                System.IO.File.AppendAllText(logPath, logMsg);
            }
            catch { }
        }
        finally
        {
            IsLoading = false;
        }
    }

    private async Task LoadCustomersAsync()
    {
        try
        {
            var customers = await _customerService.GetAllAsync(true);
            _customers.Clear();
            foreach (var c in customers)
            {
                _customers.Add(c);
            }
        }
        catch
        {
            // Ignore errors loading customers
        }
    }

    private void UpdatePaymentVisibility()
    {
        OnPropertyChanged(nameof(ShowInstallments));
        OnPropertyChanged(nameof(ShowChange));
        OnPropertyChanged(nameof(ShowCustomerSelection));
        OnPropertyChanged(nameof(CanCloseOrder));
    }

    private void UpdateChangeAndInstallmentAmount()
    {
        OnPropertyChanged(nameof(Change));
        OnPropertyChanged(nameof(InstallmentAmount));
        OnPropertyChanged(nameof(CanCloseOrder));
    }

    private bool HasValidPaymentInfo()
    {
        if (!SelectedPaymentMethod.HasValue) return false;

        return SelectedPaymentMethod.Value switch
        {
            PaymentMethod.Cash => AmountPaid.HasValue && AmountPaid.Value >= (Order?.TotalAmount ?? 0),
            PaymentMethod.CreditCard => Installments.HasValue && Installments.Value >= 1 && Installments.Value <= 12,
            PaymentMethod.DebitCard => Installments.HasValue && Installments.Value >= 1 && Installments.Value <= 12,
            PaymentMethod.Pix => AmountPaid.HasValue && AmountPaid.Value >= (Order?.TotalAmount ?? 0),
            PaymentMethod.OnAccount => SelectedCustomerId.HasValue,
            _ => false
        };
    }

    private async Task CloseOrderAsync()
    {
        if (Order is null || !CanCloseOrder || IsLoading) return;

        try
        {
            IsLoading = true;
            ErrorMessage = null;

            var request = new CloseOrderRequest
            {
                OrderId = Order.Id,
                PaymentMethod = SelectedPaymentMethod,
                AmountPaid = AmountPaid,
                Installments = Installments,
                Notes = PaymentNotes,
                CustomerId = SelectedCustomerId
            };

            Order = await _orderService.CloseAsync(request);

            UpdateCommandStates();

            _toastService.ShowSuccess("Pedido fechado com sucesso.");
            RequestClose?.Invoke();
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
            _toastService.ShowError(ex.Message);
        }
        finally
        {
            IsLoading = false;
        }
    }

    private async Task CancelOrderAsync()
    {
        if (Order is null || CanCancelOrder == false || IsLoading) return;

        var result = MessageBox.Show(
            "Tem certeza que deseja cancelar este pedido?",
            "Confirmar cancelamento",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (result != MessageBoxResult.Yes) return;

        try
        {
            IsLoading = true;
            ErrorMessage = null;

            var request = new CancelOrderRequest { OrderId = Order.Id, DeleteIfPendente = false };
            Order = await _orderService.CancelAsync(request);

            UpdateCommandStates();

            _toastService.ShowSuccess("Pedido cancelado com sucesso.");
            RequestClose?.Invoke();
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
            _toastService.ShowError(ex.Message);
        }
        finally
        {
            IsLoading = false;
        }
    }

    private void UpdateCommandStates()
    {
        OnPropertyChanged(nameof(CanCloseOrder));
        OnPropertyChanged(nameof(CanCancelOrder));
    }

    private bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (Equals(field, value)) return false;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        return true;
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}