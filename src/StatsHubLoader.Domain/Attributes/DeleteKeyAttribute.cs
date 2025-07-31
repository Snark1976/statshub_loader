using StatsHubLoader.Domain.Enums;

namespace StatsHubLoader.Domain.Attributes;

[AttributeUsage(AttributeTargets.Property, AllowMultiple = true)]
public class DeleteKeyAttribute(ComparisonOperator comparisonOperator) : ComparisonAttributeBase(comparisonOperator);