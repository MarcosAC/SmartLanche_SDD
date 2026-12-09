# Decisão de Design: TransactionScope no InventoryService

## Resumo

Apenas o método `InventoryService.AutomaticOrderDeductionAsync` usa `TransactionScope` explícito. Todos os outros services dependem do padrão `ScopedServiceBase.ExecuteInScopeAsync` que fornece transação implícita via `SaveChangesAsync` no fim do escopo.

---

## Por que TransactionScope apenas no InventoryService?

### 1. Contexto de chamada diferente

`AutomaticOrderDeductionAsync` é chamado **dentro** do escopo do `OrderService.CloseAsync`:
```csharp
// OrderService.CloseAsync
await inventoryService.AutomaticOrderDeductionAsync(order.Id, order.OrderItems.ToList(), ct);
```

O `InventoryService` **não herda de `ScopedServiceBase`** — ele recebe repositórios via injeção de construtor. Quando chamado de dentro de outro escopo, ele compartilha o mesmo `DbContext` scoped.

### 2. Operação em lote (batch) com múltiplas entidades

O método processa **múltiplos itens de estoque em um loop**:
```csharp
foreach (var orderItem in orderItems)
{
    await ProcessOrderItemAsync(orderItem, orderId, cancellationToken);
}
```

Cada iteração modifica:
- `InventoryItem.CurrentQuantity` (update)
- Adiciona `InventoryMovement` (insert)

Sem `TransactionScope`, se a iteração #3 falhar, as iterações #1 e #2 já teriam sido persistidas (já que o `DbContext` compartilhado só faz `SaveChanges` no fim do escopo **externo**).

### 3. Garantia de atomicidade no nível da operação de estoque

O `TransactionScope` cria uma **transação ambiente (ambient transaction)** que:
- Envolve todas as operações do loop
- Faz rollback automático se qualquer exceção ocorrer
- Flui corretamente através de `async/await` graças a `TransactionScopeAsyncFlowOption.Enabled`

```csharp
using var scope = new TransactionScope(TransactionScopeAsyncFlowOption.Enabled);

foreach (var orderItem in orderItems)
{
    await ProcessOrderItemAsync(orderItem, orderId, cancellationToken);
}

scope.Complete(); // Commit apenas se tudo succeed
```

---

## Por que NÃO usar TransactionScope nos outros services?

### Padrão padrão: `ScopedServiceBase.ExecuteInScopeAsync`

Todos os demais services (`OrderService`, `PaymentService`, `PendingPaymentService`, `ProductService`, etc.) herdam de `ScopedServiceBase`:

```csharp
protected async Task<TResult> ExecuteInScopeAsync<TResult>(
    Func<IServiceScope, CancellationToken, Task<TResult>> operation,
    CancellationToken cancellationToken = default)
{
    using var scope = _scopeFactory.CreateScope();
    try
    {
        var result = await operation(scope, cancellationToken);
        await CommitChangesAsync(scope, cancellationToken); // SaveChangesAsync aqui
        return result;
    }
    catch
    {
        // Rollback automático ao descartar o scope
        throw;
    }
}
```

**Vantagens deste padrão:**
- Transação implícita: `SaveChangesAsync` do EF Core já é transacional
- Uma única transação por operação de negócio
- Sem dependência de `System.Transactions` (mais portável)
- Rollback automático em exceção (scope descartado sem `Complete`)
- Compatível com qualquer provedor EF Core (SQL Server, PostgreSQL, SQLite, etc.)

### Exemplo: OrderService.CloseAsync

Esta operação complexa coordena:
1. Atualiza `Order` (status, total)
2. Processa `Payment` (via PaymentService)
3. Deduz estoque (via InventoryService.AutomaticOrderDeductionAsync)
4. Cria `PendingPayment` (se pagamento a prazo)

Tudo ocorre no **mesmo escopo** → **mesmo DbContext** → **uma transação única** no `SaveChangesAsync` final. Se qualquer passo falhar, tudo faz rollback.

---

## Comparação

| Aspecto | ScopedServiceBase (padrão) | TransactionScope (Inventory) |
|---------|---------------------------|------------------------------|
| **Escopo da transação** | Operação de negócio completa | Operação de estoque em lote |
| **Mecanismo** | `SaveChangesAsync` do EF Core | `System.Transactions` |
| **Rollback** | Automático (exception → scope disposed) | Automático (exception → scope disposed sem Complete) |
| **Portabilidade** | Qualquer provedor EF Core | Requer suporte a transações distribuídas/ambientais |
| **Uso** | 10+ services | 1 método (`AutomaticOrderDeductionAsync`) |

---

## Requisitos técnicos

Para `TransactionScope` funcionar com EF Core async:
```csharp
// Obrigatório para fluir através de await
using var scope = new TransactionScope(TransactionScopeAsyncFlowOption.Enabled);
```

**Dependência:** `System.Transactions` (incluído no .NET, mas requer provedor de banco compatível — SQL Server suporta nativamente).

---

## Alternativas consideradas

### 1. Mover lógica para OrderService
- **Contra:** Viola separação de responsabilidades (OrderService não deve conhecer detalhes de estoque)

### 2. Usar transação explícita no DbContext (`context.Database.BeginTransactionAsync()`)
- **Contra:** Requer acesso direto ao `DbContext` no service (quebra abstração do repository)

### 3. Remover TransactionScope e confiar no escopo externo
- **Risco:** Se `AutomaticOrderDeductionAsync` for chamado fora de um escopo (ex: job em background, API externa), não haveria atomicidade

### 4. Tornar InventoryService um ScopedServiceBase
- **Contra:** Mudança arquitetural significativa; repositórios injetados via construtor não funcionariam bem com o padrão de factory de scopes

---

## Conclusão

O `TransactionScope` no `InventoryService.AutomaticOrderDeductionAsync` é uma **decisão deliberada e localizada** para garantir atomicidade de uma operação em lote que:

1. Modifica múltiplas entidades independentes (`InventoryItem` + `InventoryMovement` × N)
2. É chamada dentro de outra transação (nested)
3. Deve ser atomicamente consistente por si mesma
4. Pode ser reutilizada em contextos sem escopo externo no futuro

Todos os demais services usam o padrão padrão `ScopedServiceBase` que já provê transação ACID completa via EF Core, sem dependências extras.

---

## Referências no código

- `src/SmartLanche.Application/Services/InventoryService.cs:145-157` — `AutomaticOrderDeductionAsync`
- `src/SmartLanche.Application/Services/ScopedServiceBase.cs:24-70` — Padrão base
- `src/SmartLanche.Application/Services/OrderService.cs:298-395` — `CloseAsync` (chamador)