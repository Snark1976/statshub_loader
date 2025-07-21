using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace StatsHubLoader.Domain.Attributes
{
    [AttributeUsage(AttributeTargets.Property, AllowMultiple = true)]
    public class UpdateKeyAttribute : Attribute
    {
        public ComparisonOperator Operator { get; }

        public UpdateKeyAttribute(ComparisonOperator comparisonOperator)
        {
            Operator = comparisonOperator;
        }
    }

    public enum ComparisonOperator
    {
        Equal,
        Less,
        More,
        NotEqual,
        LessOrEqual,
        MoreOrEqual
    }
}