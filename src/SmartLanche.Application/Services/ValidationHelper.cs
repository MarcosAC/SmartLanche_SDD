using SmartLanche.Domain.Entities;

namespace SmartLanche.Application.Services;

/// <summary>
/// Helper centralizado para validações comuns usadas pelos services.
/// Mantém mensagens de erro consistentes e elimina duplicação de código.
/// </summary>
public static class ValidationHelper
{
    /// <summary>
    /// Valida se uma string é obrigatória (não nula, vazia ou apenas espaços).
    /// </summary>
    /// <exception cref="ArgumentException">Lançada quando o valor é nulo ou vazio.</exception>
    public static void ValidateRequired(string? value, string paramName, string displayName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException($"O {displayName} é obrigatório.", paramName);
        }
    }

    /// <summary>
    /// Valida se uma string não excede o tamanho máximo.
    /// </summary>
    /// <exception cref="ArgumentException">Lançada quando o valor excede o tamanho máximo.</exception>
    public static void ValidateMaxLength(string value, int maxLength, string paramName, string displayName)
    {
        if (value.Length > maxLength)
        {
            throw new ArgumentException($"O {displayName} deve possuir no máximo {maxLength} caracteres.", paramName);
        }
    }

    /// <summary>
    /// Valida se um valor decimal é positivo (maior que zero).
    /// </summary>
    /// <exception cref="ArgumentException">Lançada quando o valor não é positivo.</exception>
    public static void ValidatePositive(decimal value, string paramName, string displayName)
    {
        if (value <= 0)
        {
            throw new ArgumentException($"O {displayName} deve ser maior que zero.", paramName);
        }
    }

    /// <summary>
    /// Valida se um valor decimal não é negativo (maior ou igual a zero).
    /// </summary>
    /// <exception cref="ArgumentException">Lançada quando o valor é negativo.</exception>
    public static void ValidateNonNegative(decimal value, string paramName, string displayName)
    {
        if (value < 0)
        {
            throw new ArgumentException($"O {displayName} não pode ser negativo.", paramName);
        }
    }

    /// <summary>
    /// Valida se uma quantidade inteira é positiva (maior que zero).
    /// </summary>
    /// <exception cref="ArgumentException">Lançada quando a quantidade não é positiva.</exception>
    public static void ValidateQuantity(int quantity, string paramName)
    {
        if (quantity <= 0)
        {
            throw new ArgumentException("A quantidade deve ser maior que zero.", paramName);
        }
    }

    /// <summary>
    /// Valida se um valor decimal de quantidade é positivo (maior que zero).
    /// </summary>
    /// <exception cref="ArgumentException">Lançada quando a quantidade não é positiva.</exception>
    public static void ValidateQuantity(decimal quantity, string paramName)
    {
        if (quantity <= 0)
        {
            throw new ArgumentException("A quantidade deve ser maior que zero.", paramName);
        }
    }

    /// <summary>
    /// Valida se a data de término não é anterior à data de início.
    /// </summary>
    /// <exception cref="ArgumentException">Lançada quando a data de término é anterior à de início.</exception>
    public static void ValidateDateRange(DateTime startDate, DateTime? endDate, string paramName)
    {
        if (endDate.HasValue && endDate.Value < startDate)
        {
            throw new ArgumentException("A data de término não pode ser anterior à data de início.", paramName);
        }
    }

    /// <summary>
    /// Valida se uma entidade existe (não é nula).
    /// </summary>
    /// <exception cref="InvalidOperationException">Lançada quando a entidade não é encontrada.</exception>
    public static T ValidateExists<T>(T? entity, string entityName, int id) where T : class
    {
        if (entity is null)
        {
            throw new InvalidOperationException($"{entityName} não existe.");
        }
        return entity;
    }

    /// <summary>
    /// Valida se uma entidade existe (não é nula) - sobrecarga sem ID.
    /// </summary>
    /// <exception cref="InvalidOperationException">Lançada quando a entidade não é encontrada.</exception>
    public static T ValidateExists<T>(T? entity, string entityName) where T : class
    {
        if (entity is null)
        {
            throw new InvalidOperationException($"{entityName} não existe.");
        }
        return entity;
    }

    /// <summary>
    /// Valida se uma entidade está ativa com mensagem personalizada.
    /// </summary>
    /// <exception cref="InvalidOperationException">Lançada quando a entidade está inativa.</exception>
    public static void ValidateActive<T>(T entity, string inactiveMessage) where T : class, IEntity
    {
        if (!entity.IsActive)
        {
            throw new InvalidOperationException(inactiveMessage);
        }
    }

    /// <summary>
    /// Valida se uma entidade existe e está ativa.
    /// </summary>
    /// <exception cref="InvalidOperationException">Lançada quando a entidade não é encontrada ou está inativa.</exception>
    public static T ValidateExistsAndActive<T>(T? entity, string entityName, int id, string inactiveMessage) where T : class, IEntity
    {
        var found = ValidateExists(entity, entityName, id);
        ValidateActive(found, inactiveMessage);
        return found;
    }

    /// <summary>
    /// Valida se uma entidade existe e está ativa - sobrecarga sem ID.
    /// </summary>
    /// <exception cref="InvalidOperationException">Lançada quando a entidade não é encontrada ou está inativa.</exception>
    public static T ValidateExistsAndActive<T>(T? entity, string entityName, string inactiveMessage) where T : class, IEntity
    {
        var found = ValidateExists(entity, entityName);
        ValidateActive(found, inactiveMessage);
        return found;
    }
}