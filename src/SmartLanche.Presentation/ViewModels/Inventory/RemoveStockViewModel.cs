using System.Windows.Input;
using SmartLanche.Application.DTOs;
using SmartLanche.Application.Interfaces;
using SmartLanche.Domain.Enums;
using SmartLanche.Presentation.Commands;
using SmartLanche.Presentation.Services;
using Microsoft.Extensions.DependencyInjection;

namespace SmartLanche.Presentation.ViewModels.Inventory;

public sealed class RemoveStockViewModel : ScopedViewModelBase
{
    private readonly IToastNotificationService _toastService;

    private int _quantity;
    private string _note = string.Empty;
    private bool _isSaving;
    private decimal _minQuantity;

    public event Action? RequestClose;

    public int InventoryItemId { get; private set; }
    public string ProductName { get; private set; } = string.Empty;
    public decimal CurrentQuantity { get; private set; }

    public int Quantity
    {
        get => _quantity;
        set => SetProperty(ref _quantity, value);
    }

    public string Note
    {
        get => _note;
        set => SetProperty(ref _note, value);
    }

    // XAML-friendly aliases
    public string Reason
    {
        get => _note;
        set => Note = value;
    }

    public decimal MinQuantity
    {
        get => _minQuantity;
        private set => SetProperty(ref _minQuantity, value);
    }

    public bool IsLowStock => CurrentQuantity <= MinQuantity;

    public bool IsSaving
    {
        get => _isSaving;
        private set => SetProperty(ref _isSaving, value);
    }

    public ICommand SaveCommand { get; }
    public ICommand CancelCommand { get; }

    public RemoveStockViewModel(
        IServiceScopeFactory scopeFactory,
        IToastNotificationService toastService)
        : base(scopeFactory)
    {
        _toastService = toastService ?? throw new ArgumentNullException(nameof(toastService));

        SaveCommand = new RelayCommand(async _ => await SaveAsync(), _ => Quantity > 0 && Quantity <= CurrentQuantity && !IsSaving);
        CancelCommand = new RelayCommand(_ => RequestClose?.Invoke());
    }

    public void Initialize(int inventoryItemId, string productName, decimal currentQuantity, decimal minQuantity = 0)
    {
        InventoryItemId = inventoryItemId;
        ProductName = productName;
        CurrentQuantity = currentQuantity;
        MinQuantity = minQuantity;
        Quantity = 1;
        Note = string.Empty;
        OnPropertyChanged(nameof(ProductName));
        OnPropertyChanged(nameof(CurrentQuantity));
        OnPropertyChanged(nameof(MinQuantity));
        OnPropertyChanged(nameof(IsLowStock));
    }

    private async Task SaveAsync()
    {
        if (Quantity <= 0 || Quantity > CurrentQuantity)
            return;

        IsSaving = true;

        try
        {
            await ExecuteInScopeAsync(async (scope, ct) =>
            {
                var service = scope.ServiceProvider.GetRequiredService<IInventoryService>();
                var request = new RegisterExitRequest
                {
                    InventoryItemId = InventoryItemId,
                    Quantity = Quantity,
                    Reason = InventoryMovementReason.Adjustment,
                    Notes = Note
                };

                await service.RegisterExitAsync(request);
            });

            _toastService.ShowSuccess("Saída de estoque registrada com sucesso");
            RequestClose?.Invoke();
        }
        catch (Exception ex)
        {
            _toastService.ShowError($"Erro ao registrar saída: {ex.Message}");
        }
        finally
        {
            IsSaving = false;
        }
    }
}