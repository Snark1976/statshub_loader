namespace StatsHubLoader.Domain.Attributes;

[AttributeUsage(AttributeTargets.Property)]
public class OrderByAttribute(int order) : Attribute
{
    public int Order { get; } = order;
}