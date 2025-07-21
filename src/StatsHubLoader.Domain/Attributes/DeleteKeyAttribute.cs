using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using StatsHubLoader.Domain.Enums;

namespace StatsHubLoader.Domain.Attributes
{
    [AttributeUsage(AttributeTargets.Property, AllowMultiple = true)]
    public class DeleteKeyAttribute : Attribute
    {
        public ComparisonOperator Operator { get; }

        public DeleteKeyAttribute(ComparisonOperator comparisonOperator)
        {
            Operator = comparisonOperator;
        }
    }
}