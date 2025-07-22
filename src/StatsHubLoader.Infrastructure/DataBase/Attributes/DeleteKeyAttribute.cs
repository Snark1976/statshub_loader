using StatsHubLoader.Infrastructure.DataBase.Enums;

namespace StatsHubLoader.Infrastructure.DataBase.Attributes;

[AttributeUsage(AttributeTargets.Property, AllowMultiple = true)]
public class DeleteKeyAttribute(ComparisonOperator comparisonOperator) : ComparisonAttributeBase(comparisonOperator);