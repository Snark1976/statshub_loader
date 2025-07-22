using StatsHubLoader.Infrastructure.DataBase.Enums;

namespace StatsHubLoader.Infrastructure.DataBase.Attributes;

public abstract class ComparisonAttributeBase(ComparisonOperator comparisonOperator) : Attribute
{
    public ComparisonOperator Operator { get; } = comparisonOperator;
}