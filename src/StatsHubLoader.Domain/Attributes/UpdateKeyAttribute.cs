using StatsHubLoader.Domain.Enums;

namespace StatsHubLoader.Domain.Attributes;

[AttributeUsage(AttributeTargets.Property, AllowMultiple = true)]
public class UpdateKeyAttribute(ComparisonOperator comparisonOperator)  : ComparisonAttributeBase(comparisonOperator);