using System.Collections.ObjectModel;

namespace Origens.Biology;

public sealed record ResourceStock(string Id, double Stock, double Capacity, double RegenerationPerTick, string Unit);
public sealed record ResourceDemand(string ResourceId, double PerCapita, bool Essential = true);
public sealed record ResourceConsumer(string Id, long Population, IReadOnlyList<ResourceDemand> Demands);

public sealed record ResourceBalance(
    string ResourceId,
    double InitialStock,
    double RequestedRegeneration,
    double RegenerationAdded,
    double TotalDemand,
    double AvailableAfterRegeneration,
    double Consumed,
    double FinalStock,
    double DiscardedOverflow,
    double Fulfillment,
    string Unit);

public sealed record ResourceEnvironmentResult(
    IReadOnlyDictionary<string, ResourceStock> FinalStocks,
    IReadOnlyDictionary<string, ResourceBalance> Balances,
    IReadOnlyDictionary<string, double> SatisfactionByConsumer);

/// <summary>Shared proportional allocation for one aggregate habitat tick.</summary>
public static class MultiResourceEnvironment
{
    public static ResourceEnvironmentResult AllocateTick(
        IEnumerable<ResourceStock> stocks,
        IEnumerable<ResourceConsumer> consumers)
    {
        ArgumentNullException.ThrowIfNull(stocks);
        ArgumentNullException.ThrowIfNull(consumers);
        var stockList = stocks.ToArray();
        var consumerList = consumers.ToArray();
        var stockById = new Dictionary<string, ResourceStock>(StringComparer.Ordinal);

        foreach (var stock in stockList)
        {
            ValidateStock(stock);
            if (!stockById.TryAdd(stock.Id, stock))
                throw new ArgumentException($"Duplicate resource stock ID: {stock.Id}.", nameof(stocks));
        }

        var consumerIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var consumer in consumerList)
        {
            ValidateConsumer(consumer);
            if (!consumerIds.Add(consumer.Id))
                throw new ArgumentException($"Duplicate consumer ID: {consumer.Id}.", nameof(consumers));

            var demandIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var demand in consumer.Demands)
            {
                ValidateDemand(demand);
                if (!demandIds.Add(demand.ResourceId))
                    throw new ArgumentException($"Duplicate demand for {consumer.Id}/{demand.ResourceId}.", nameof(consumers));
                if (!stockById.ContainsKey(demand.ResourceId))
                    throw new ArgumentException($"Demand references unknown resource: {demand.ResourceId}.", nameof(consumers));
            }
        }

        var finalStocks = new Dictionary<string, ResourceStock>(StringComparer.Ordinal);
        var balances = new Dictionary<string, ResourceBalance>(StringComparer.Ordinal);
        var fulfillmentByResource = new Dictionary<string, double>(StringComparer.Ordinal);

        foreach (var stock in stockList.OrderBy(item => item.Id, StringComparer.Ordinal))
        {
            var added = Math.Min(stock.RegenerationPerTick, stock.Capacity - stock.Stock);
            var available = stock.Stock + added;
            var demandTotal = 0.0;
            foreach (var consumer in consumerList.OrderBy(item => item.Id, StringComparer.Ordinal))
            {
                var demand = consumer.Demands.FirstOrDefault(item => item.ResourceId == stock.Id);
                if (demand is null || demand.PerCapita == 0 || consumer.Population == 0) continue;
                var requested = consumer.Population * demand.PerCapita;
                EnsureFinite(requested, $"Demand overflow for {consumer.Id}/{stock.Id}.");
                demandTotal += requested;
                EnsureFinite(demandTotal, $"Aggregate demand overflow for {stock.Id}.");
            }

            var fulfillment = demandTotal == 0 ? 1 : Math.Min(1, available / demandTotal);
            var consumed = Math.Min(available, demandTotal);
            var final = available - consumed;
            var discarded = stock.RegenerationPerTick - added;
            fulfillmentByResource.Add(stock.Id, fulfillment);
            finalStocks.Add(stock.Id, stock with { Stock = final });
            balances.Add(stock.Id, new ResourceBalance(
                stock.Id, stock.Stock, stock.RegenerationPerTick, added, demandTotal,
                available, consumed, final, discarded, fulfillment, stock.Unit));
        }

        var satisfaction = new Dictionary<string, double>(StringComparer.Ordinal);
        foreach (var consumer in consumerList.OrderBy(item => item.Id, StringComparer.Ordinal))
        {
            var limiting = consumer.Demands
                .Where(demand => demand.Essential && demand.PerCapita > 0 && consumer.Population > 0)
                .Select(demand => fulfillmentByResource[demand.ResourceId])
                .ToArray();
            satisfaction.Add(consumer.Id, limiting.Length == 0 ? 1 : limiting.Min());
        }

        return new ResourceEnvironmentResult(
            new ReadOnlyDictionary<string, ResourceStock>(finalStocks),
            new ReadOnlyDictionary<string, ResourceBalance>(balances),
            new ReadOnlyDictionary<string, double>(satisfaction));
    }

    private static void ValidateStock(ResourceStock stock)
    {
        ArgumentNullException.ThrowIfNull(stock);
        if (string.IsNullOrWhiteSpace(stock.Id) || string.IsNullOrWhiteSpace(stock.Unit))
            throw new ArgumentException("Resource IDs and units must be non-empty.");
        EnsureFinite(stock.Stock, $"{stock.Id}.stock");
        EnsureFinite(stock.Capacity, $"{stock.Id}.capacity");
        EnsureFinite(stock.RegenerationPerTick, $"{stock.Id}.regeneration");
        if (stock.Stock < 0 || stock.Capacity <= 0 || stock.RegenerationPerTick < 0 || stock.Stock > stock.Capacity)
            throw new ArgumentOutOfRangeException(nameof(stock), $"Invalid stock or capacity for resource {stock.Id}.");
    }

    private static void ValidateConsumer(ResourceConsumer consumer)
    {
        ArgumentNullException.ThrowIfNull(consumer);
        if (string.IsNullOrWhiteSpace(consumer.Id))
            throw new ArgumentException("Consumer IDs must be non-empty.");
        if (consumer.Population < 0)
            throw new ArgumentOutOfRangeException(nameof(consumer), "Population cannot be negative.");
        ArgumentNullException.ThrowIfNull(consumer.Demands);
    }

    private static void ValidateDemand(ResourceDemand demand)
    {
        ArgumentNullException.ThrowIfNull(demand);
        if (string.IsNullOrWhiteSpace(demand.ResourceId))
            throw new ArgumentException("Demand resource IDs must be non-empty.");
        EnsureFinite(demand.PerCapita, $"{demand.ResourceId}.perCapita");
        if (demand.PerCapita < 0)
            throw new ArgumentOutOfRangeException(nameof(demand), "Per-capita demand cannot be negative.");
    }

    private static void EnsureFinite(double value, string name)
    {
        if (!double.IsFinite(value))
            throw new ArgumentOutOfRangeException(name, "Value must be finite.");
    }
}
