using StatsHubLoader.Domain.Enums;

namespace StatsHubLoader.Domain.Attributes;

public abstract class ComparisonAttributeBase(ComparisonOperator comparisonOperator) : Attribute
{
    public ComparisonOperator Operator { get; } = comparisonOperator;
}