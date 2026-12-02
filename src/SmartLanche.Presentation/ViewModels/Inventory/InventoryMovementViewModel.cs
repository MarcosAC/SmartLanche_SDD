using System.Collections.ObjectModel;
using System.Windows.Input;
using SmartLanche.Application.DTOs;
using SmartLanche.Application.Interfaces;
using SmartLanche.Domain.Enums;
using SmartLanche.Presentation.Commands;
using SmartLanche.Presentation.Services;
using Microsoft.Extensions.DependencyInjection;

namespace SmartLanche.Presentation.ViewModels.Inventory;

public sealed class InventoryMovementViewModel : ScopedViewModelBase
{
    private readonly IToastNotificationService _toastService;

    private ObservableCollection<InventoryMovementDto> _movements = [];
    private int _inventoryItemId;
    private DateTime? _dateFrom;
    private DateTime? _dateTo;
    private InventoryMovementType? _filterType;
    private string _searchText = string.Empty;
    private string? _sortColumn;
    private bool _sortDescending;

    public event Action? RequestClose;

    public ObservableCollection<InventoryMovementDto> Movements
    {
        get => _movements;
        private set => SetProperty(ref _movements, value);
    }

    public int InventoryItemId
    {
        get => _inventoryItemId;
        private set => SetProperty(ref _inventoryItemId, value);
    }

    public string ProductName { get; private set; } = string.Empty;

    public DateTime? DateFrom
    {
        get => _dateFrom;
        set
        {
            if (SetProperty(ref _dateFrom, value))
                _ = LoadAsync();
        }
    }

    public DateTime? DateTo
    {
        get => _dateTo;
        set
        {
            if (SetProperty(ref _dateTo, value))
                _ = LoadAsync();
        }
    }

    public InventoryMovementType? FilterType
    {
        get => _filterType;
        set
        {
            if (SetProperty(ref _filterType, value))
                _ = LoadAsync();
        }
    }

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (SetProperty(ref _searchText, value))
            {
                _ = LoadAsync();
            }
        }
    }

    public string? SortColumn
    {
        get => _sortColumn;
        set
        {
            if (SetProperty(ref _sortColumn, value))
            {
                _ = LoadAsync();
            }
        }
    }

    public bool SortDescending
    {
        get => _sortDescending;
        set
        {
            if (SetProperty(ref _sortDescending, value))
            {
                _ = LoadAsync();
            }
        }
    }

    // IsLoading is inherited from ScopedViewModelBase -> ViewModelBase

    public ICommand LoadCommand { get; }
    public ICommand RefreshCommand { get; }
    public ICommand CloseCommand { get; }

    public InventoryMovementViewModel(
        IServiceScopeFactory scopeFactory,
        IToastNotificationService toastService)
        : base(scopeFactory)
    {
        _toastService = toastService ?? throw new ArgumentNullException(nameof(toastService));

        LoadCommand = new RelayCommand(async _ => await LoadAsync());
        RefreshCommand = new RelayCommand(async _ => await LoadAsync());
        CloseCommand = new RelayCommand(_ => RequestClose?.Invoke());
    }

    public void Initialize(int inventoryItemId, string productName)
    {
        InventoryItemId = inventoryItemId;
        ProductName = productName;
        OnPropertyChanged(nameof(ProductName));
        _ = LoadAsync();
    }

    public async Task LoadAsync()
    {
        if (IsLoading)
            return;

        await ExecuteWithLoadingInScopeAsync(async (scope, ct) =>
        {
            var service = scope.ServiceProvider.GetRequiredService<IInventoryMovementService>();
            var movements = await service.GetByItemAsync(InventoryItemId, DateFrom, DateTo, ct);

            // Apply search filter (client-side)
            if (!string.IsNullOrWhiteSpace(SearchText))
            {
                var searchTerm = SearchText.ToLowerInvariant();
                movements = ApplySearchFilter(movements, searchTerm).ToList();
            }

            // Apply type filter
            if (FilterType.HasValue)
            {
                movements = movements.Where(m => m.Tipo == FilterType.Value).ToList();
            }

            // Apply sorting
            movements = ApplySort(movements).ToList();

            Movements.Clear();
            foreach (var item in movements)
            {
                Movements.Add(item);
            }
        });
    }

    private IReadOnlyList<InventoryMovementDto> ApplySearchFilter(IReadOnlyList<InventoryMovementDto> items, string searchTerm)
    {
        if (string.IsNullOrWhiteSpace(searchTerm))
            return items.ToList();

        var term = searchTerm.ToLowerInvariant();
        return items.Where(m =>
            (m.ItemName?.ToLowerInvariant().Contains(term) ?? false) ||
            (m.Notes?.ToLowerInvariant().Contains(term) ?? false) ||
            (m.ReferenceId?.ToLowerInvariant().Contains(term) ?? false) ||
            (m.Tipo.ToString().ToLowerInvariant().Contains(term)) ||
            (m.Origin?.ToLowerInvariant().Contains(term) ?? false)
        ).ToList();
    }

    private IReadOnlyList<InventoryMovementDto> ApplySort(IReadOnlyList<InventoryMovementDto> items)
    {
        if (string.IsNullOrWhiteSpace(SortColumn))
        {
            return items
                .OrderByDescending(m => m.DateTime)
                .ToList();
        }

        var sorted = SortColumn.ToLowerInvariant() switch
        {
            "datetime" or "data" => items.OrderBy(m => m.DateTime),
            "itemname" or "item" or "produto" => items.OrderBy(m => m.ItemName),
            "type" or "tipo" => items.OrderBy(m => m.Tipo),
            "quantity" or "quantidade" => items.OrderBy(m => m.Quantity),
            "unitprice" or "valorunitario" or "valor" => items.OrderBy(m => m.UnitPrice),
            "totalvalue" or "valortotal" => items.OrderBy(m => m.TotalValue),
            "origin" or "origem" => items.OrderBy(m => m.Origin),
            "notes" or "observacoes" => items.OrderBy(m => m.Notes),
            "referenceid" or "referencia" => items.OrderBy(m => m.ReferenceId),
            _ => items.OrderByDescending(m => m.DateTime)
        };

        return SortDescending ? sorted.Reverse().ToList() : sorted.ToList();
    }
}