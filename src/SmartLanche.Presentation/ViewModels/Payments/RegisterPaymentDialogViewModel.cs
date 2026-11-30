using SmartLanche.Application.DTOs;
using SmartLanche.Application.Interfaces;
using SmartLanche.Domain.Enums;
using SmartLanche.Presentation.Commands;
using SmartLanche.Presentation.Services;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;

namespace SmartLanche.Presentation.ViewModels.Payments;

public sealed class RegisterPaymentDialogViewModel : INotifyPropertyChanged
{
    private readonly PendingPaymentDto _pendingPayment;
    private readonly IPendingPaymentService _pendingPaymentService;
    private readonly IToastNotificationService _toastService;

    private decimal? _valorPagamento;
    private PaymentMethod _selectedPaymentMethod = PaymentMethod.Cash;
    private string? _observacoes;
    private string? _validationError;

    public event PropertyChangedEventHandler? PropertyChanged;
    public event Action<bool?>? RequestClose;

    public RegisterPaymentDialogViewModel(
        PendingPaymentDto pendingPayment,
        IPendingPaymentService pendingPaymentService,
        IToastNotificationService toastService)
    {
        _pendingPayment = pendingPayment ?? throw new ArgumentNullException(nameof(pendingPayment));
        _pendingPaymentService = pendingPaymentService ?? throw new ArgumentNullException(nameof(pendingPaymentService));
        _toastService = toastService ?? throw new ArgumentNullException(nameof(toastService));

        ValorPagamento = null;

        ConfirmCommand = new AsyncRelayCommand(_ => ConfirmAsync(), _ => CanConfirm);
        CancelCommand = new RelayCommand(_ => RequestClose?.Invoke(false));
    }

    public PendingPaymentDto PendingPayment => _pendingPayment;

    public PaymentMethod[] FormasPagamento => Enum.GetValues<PaymentMethod>();

    public decimal? ValorPagamento
    {
        get => _valorPagamento;
        set
        {
            if (SetProperty(ref _valorPagamento, value))
            {
                OnPropertyChanged(nameof(CanConfirm));
            }
        }
    }

    public PaymentMethod SelectedPaymentMethod
    {
        get => _selectedPaymentMethod;
        set
        {
            if (SetProperty(ref _selectedPaymentMethod, value))
            {
                OnPropertyChanged(nameof(CanConfirm));
            }
        }
    }

    public string? Observacoes
    {
        get => _observacoes;
        set => SetProperty(ref _observacoes, value);
    }

    public string? ValidationError
    {
        get => _validationError;
        private set => SetProperty(ref _validationError, value);
    }

    public bool CanConfirm => true;

    public ICommand ConfirmCommand { get; }
    public ICommand CancelCommand { get; }

    private void Validate()
    {
        if (!ValorPagamento.HasValue || ValorPagamento.Value <= 0)
        {
            ValidationError = "Informe um valor válido maior que zero.";
            return;
        }

        if (ValorPagamento.Value > _pendingPayment.PendingBalance + 0.01m)
        {
            ValidationError = $"Valor excede o saldo pendente (R$ {_pendingPayment.PendingBalance:N2}).";
            return;
        }

        ValidationError = null;
    }

    private async Task ConfirmAsync()
    {
        Validate();

        if (!string.IsNullOrWhiteSpace(ValidationError))
            return;

        try
        {
            var valor = ValorPagamento!.Value;

            var request = new RegisterPendingPaymentRequest
            {
                PendingPaymentId = _pendingPayment.Id,
                Amount = valor,
                PaymentMethod = SelectedPaymentMethod,
                Notes = string.IsNullOrWhiteSpace(Observacoes) ? null : Observacoes
            };

            var result = await _pendingPaymentService.RegisterPaymentAsync(request);

            if (result.Success)
            {
                _toastService.ShowSuccess($"Pagamento de R$ {valor:N2} registrado com sucesso!");
                RequestClose?.Invoke(true);
            }
            else
            {
                ValidationError = result.ErrorMessage ?? "Erro ao registrar pagamento.";
            }
        }
        catch (Exception ex)
        {
            ValidationError = $"Erro: {ex.Message}";
        }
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