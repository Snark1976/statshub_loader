using StatsHubLoader.Domain.Enums;

namespace StatsHubLoader.Domain.Attributes;

[AttributeUsage(AttributeTargets.Property, AllowMultiple = true)]
public class SelectKeyAttribute(ComparisonOperator comparisonOperator)  : ComparisonAttributeBase(comparisonOperator);