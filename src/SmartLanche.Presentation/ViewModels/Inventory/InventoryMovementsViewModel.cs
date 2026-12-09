using System.Collections.ObjectModel;
using SmartLanche.Application.DTOs;
using SmartLanche.Application.Interfaces;
using SmartLanche.Domain.Enums;
using SmartLanche.Presentation.Commands;
using SmartLanche.Presentation.Services;
using System.Windows.Input;
using Microsoft.Extensions.DependencyInjection;

namespace SmartLanche.Presentation.ViewModels.Inventory;

public sealed class InventoryMovementsViewModel : ScopedViewModelBase
{
    private readonly IToastNotificationService _toastService;

    private StockStatus? _filterStatus;
    private InventoryMovementType? _filterType;
    private InventoryMovementFilter _filter = new()
    {
        ItemId = null,
        FromDate = DateTime.Today.AddDays(-30),
        ToDate = DateTime.Today,
        Type = null,
        Reason = null,
        OrderId = null,
        ComboId = null,
        SearchTerm = null,
        Page = 1,
        PageSize = 50
    };
    private InventoryMovementSummaryDto? _summary;
    private string _statusText = string.Empty;
    private string _searchText = string.Empty;
    private string? _sortColumn;
    private bool _sortDescending;

    public ICommand LoadCommand { get; }
    public ICommand RefreshCommand { get; }
    public ICommand ClearFiltersCommand { get; }

    public ObservableCollection<InventoryMovementDto> Items { get; } = [];

    public StockStatus? FilterStatus
    {
        get => _filterStatus;
        set
        {
            if (SetProperty(ref _filterStatus, value))
            {
                _ = LoadAsync();
            }
        }
    }

    public InventoryMovementType? FilterType
    {
        get => _filterType;
        set
        {
            if (SetProperty(ref _filterType, value))
            {
                Filter.Type = value;
                _ = LoadAsync();
            }
        }
    }

    public InventoryMovementFilter Filter
    {
        get => _filter;
        private set => SetProperty(ref _filter, value);
    }

    public InventoryMovementSummaryDto? Summary
    {
        get => _summary;
        private set => SetProperty(ref _summary, value);
    }

    public string StatusText
    {
        get => _statusText;
        private set => SetProperty(ref _statusText, value);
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

    public InventoryMovementsViewModel(
        IServiceScopeFactory scopeFactory,
        IToastNotificationService toastService)
        : base(scopeFactory)
    {
        _toastService = toastService ?? throw new ArgumentNullException(nameof(toastService));

        LoadCommand = new RelayCommand(async _ => await LoadAsync());
        RefreshCommand = new RelayCommand(async _ => await LoadAsync());
        ClearFiltersCommand = new RelayCommand(OnClearFilters);
    }

    public async Task LoadAsync()
    {
        if (IsLoading)
            return;

        await ExecuteWithLoadingInScopeAsync(async (scope, ct) =>
        {
            var service = scope.ServiceProvider.GetRequiredService<IInventoryMovementService>();
            var movements = await service.GetFilteredAsync(
                Filter.ItemId,
                Filter.FromDate,
                Filter.ToDate,
                Filter.Type,
                Filter.Reason,
                Filter.OrderId,
                Filter.ComboId,
                Filter.SearchTerm,
                Filter.Page,
                Filter.PageSize,
                ct);

            // Apply search filter (client-side)
            if (!string.IsNullOrWhiteSpace(SearchText))
            {
                var searchTerm = SearchText.ToLowerInvariant();
                movements = ApplySearchFilter(movements, searchTerm).ToList();
            }
            else if (FilterStatus.HasValue)
            {
                movements = ApplySearchFilter(movements, string.Empty).ToList();
            }

            // Apply sorting
            movements = ApplySort(movements).ToList();

            Items.Clear();
            foreach (var item in movements)
            {
                Items.Add(item);
            }

            StatusText = $"{Items.Count} movimentação(ões) encontrada(s)";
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
            (m.Type.ToString().ToLowerInvariant().Contains(term)) ||
            (m.Origin.ToLowerInvariant().Contains(term))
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
            "type" or "tipo" => items.OrderBy(m => m.Type),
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

    private void OnClearFilters(object? _)
    {
        Filter = new InventoryMovementFilter
        {
            ItemId = null,
            FromDate = DateTime.Today.AddDays(-30),
            ToDate = DateTime.Today,
            Type = null,
            Reason = null,
            OrderId = null,
            ComboId = null,
            SearchTerm = null,
            Page = 1,
            PageSize = 50
        };

        FilterType = null;
        SearchText = string.Empty;
        FilterStatus = null;
        LoadCommand.Execute(null);
    }
}