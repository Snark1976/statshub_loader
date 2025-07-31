namespace StatsHubLoader.Domain.Exceptions;

public class SchemaMismatchException(string tableName, IEnumerable<string> mismatches) : Exception
{
    public override string Message => 
        $"Schema mismatch for table '{tableName}'. Mismatches: {string.Join(", ", mismatches)}";
}