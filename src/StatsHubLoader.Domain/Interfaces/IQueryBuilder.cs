using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace StatsHubLoader.Domain.Interfaces
{
    public interface IQueryBuilder
    {
        IQueryBuilder Table(string tableName);
        IQueryBuilder Update(Dictionary<string, object> values);
        IQueryBuilder Where(string condition, params object[] conditionParams);
        IQueryBuilder Delete();
        IQueryBuilder Select(string columns);
        IQueryBuilder From(string tableName);
        string Build();
    }
}