using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using StatsHubLoader.Domain.Interfaces;

namespace StatsHubLoader.Infrastructure.DataBase
{

    /// <summary>
    /// Класс для построения SQL-запросов для ClickHouse.
    /// <example>
    /// Пример использования:
    /// <code>
    /// var updateQuery = new ClickHouseQueryBuilder()
    ///     .Table("users")
    ///     .Update(new Dictionary&lt;string, object&gt;
    ///     {
    ///         ["name"] = "John Doe",
    ///         ["age"] = 30,
    ///         ["last_login"] = DateTime.Now
    ///     })
    ///     .Where("id = {0}", 123)
    ///     .Build();
    /// // Результат: ALTER TABLE `users` UPDATE `name` = 'John Doe', `age` = 30, 
    /// // `last_login` = '2023-11-15 14:30:00' WHERE id = 123
    /// 
    /// var deleteQuery = new ClickHouseQueryBuilder()
    ///     .Table("users")
    ///     .Delete()
    ///     .Where("id = {0}", 123)
    ///     .Build();
    /// // Результат: ALTER TABLE `users` DELETE WHERE id = 123
    /// 
    /// var selectQuery = new ClickHouseQueryBuilder()
    ///     .Select("id, name, age")
    ///     .From("users")
    ///     .Where("age > {0}", 18)
    ///     .Build();
    /// // Результат: SELECT id, name, age FROM `users` WHERE age > 18
    /// </code>
    /// </example>
    /// </summary>
    public class ClickHouseQueryBuilder : IQueryBuilder
    {
        private string _tableName;
        private readonly List<string> _setClauses;
        private readonly List<string> _whereClauses;
        private readonly Dictionary<string, object> _parameters;
        private int _paramCounter;
        private QueryType _queryType;
        private readonly List<string> _selectColumns;

        private enum QueryType
        {
            None,
            Update,
            Delete,
            Select
        }

        public ClickHouseQueryBuilder()
        {
            _setClauses = new List<string>();
            _whereClauses = new List<string>();
            _parameters = new Dictionary<string, object>();
            _selectColumns = new List<string>();
            _paramCounter = 0;
            _queryType = QueryType.None;
        }

        public IQueryBuilder Table(string tableName)
        {
            if (string.IsNullOrWhiteSpace(tableName))
                throw new ArgumentException("Table name cannot be empty.", nameof(tableName));

            _tableName = tableName;
            return this;
        }

        public IQueryBuilder From(string tableName)
        {
            return Table(tableName);
        }

        /// <summary>
        /// Добавляет поля для обновления
        /// </summary>
        /// <param name="values">Словарь поле-значение</param>
        /// <returns>Текущий экземпляр построителя запросов</returns>
        public IQueryBuilder Update(Dictionary<string, object> values)
        {
            if (values == null || values.Count == 0)
                throw new ArgumentException("Values dictionary cannot be empty.", nameof(values));

            _queryType = QueryType.Update;
            _selectColumns.Clear();

            foreach (var kvp in values)
            {
                var paramName = $"p{_paramCounter++}";
                _setClauses.Add($"{EscapeIdentifier(kvp.Key)} = {{{paramName}}}");
                _parameters[paramName] = kvp.Value;
            }

            return this;
        }


        /// <summary>
        /// Устанавливает тип запроса DELETE
        /// </summary>
        /// <returns>Текущий экземпляр построителя запросов</returns>
        public IQueryBuilder Delete()
        {
            _queryType = QueryType.Delete;
            _setClauses.Clear();
            _selectColumns.Clear();
            return this;
        }

        
        /// <summary>
        /// Устанавливает тип запроса SELECT и колонки для выборки
        /// </summary>
        /// <param name="columns">Список колонок через запятую</param>
        /// <returns>Текущий экземпляр построителя запросов</returns>
        public IQueryBuilder Select(string columns)
        {
            if (string.IsNullOrWhiteSpace(columns))
                throw new ArgumentException("Columns cannot be empty.", nameof(columns));

            _queryType = QueryType.Select;
            _setClauses.Clear();
            _selectColumns.Clear();

            if (columns.Trim() == "*")
            {
                _selectColumns.Add("*");
            }
            else
            {
                var columnList = columns.Split(',')
                    .Select(c => c.Trim())
                    .Where(c => !string.IsNullOrEmpty(c));

                if (!columnList.Any())
                    throw new ArgumentException("Columns cannot be empty.", nameof(columns));

                _selectColumns.AddRange(columnList);
            }

            return this;
        }
        /// <summary>
        /// Добавляет условие WHERE
        /// </summary>
        /// <param name="condition">Условие с плейсхолдерами {0}, {1} и т.д.</param>
        /// <param name="conditionParams">Параметры для подстановки в условие</param>
        /// <returns>Текущий экземпляр построителя запросов</returns>
        public IQueryBuilder Where(string condition, params object[] conditionParams)
        {
            if (string.IsNullOrWhiteSpace(condition))
                throw new ArgumentException("Condition cannot be empty.", nameof(condition));

            for (int i = 0; i < conditionParams.Length; i++)
            {
                var paramName = $"p{_paramCounter++}";
                condition = condition.Replace($"{{{i}}}", $"{{{paramName}}}");
                _parameters[paramName] = conditionParams[i];
            }

            _whereClauses.Add(condition);
            return this;
        }

        /// <summary>
        /// Строит итоговый SQL-запрос
        /// </summary>
        /// <returns>Строка SQL-запроса</returns>
        public string Build()
        {
            if (string.IsNullOrWhiteSpace(_tableName) && _queryType != QueryType.None)
                throw new InvalidOperationException("Table name must be specified.");

            var sqlBuilder = new StringBuilder();

            switch (_queryType)
            {
                case QueryType.Update:
                    if (!_setClauses.Any())
                        throw new InvalidOperationException("No fields to update specified.");
                    if (_whereClauses.Count == 0)
                        throw new InvalidOperationException("DELETE statement must have WHERE clause.");
                    sqlBuilder.Append($"ALTER TABLE {EscapeIdentifier(_tableName)} UPDATE ");
                    sqlBuilder.Append(string.Join(", ", _setClauses));
                    break;

                case QueryType.Delete:
                    if (_whereClauses.Count == 0)
                        throw new InvalidOperationException("DELETE statement must have WHERE clause.");
                    sqlBuilder.Append($"ALTER TABLE {EscapeIdentifier(_tableName)} DELETE");
                    break;
                case QueryType.Select:
                    if (!_selectColumns.Any())
                        throw new InvalidOperationException("No columns to select specified.");

                    sqlBuilder.Append("SELECT ");
                    sqlBuilder.Append(string.Join(", ", _selectColumns.Select(EscapeIdentifier)));
                    sqlBuilder.Append($" FROM {EscapeIdentifier(_tableName)}");
                    break;

                default:
                    throw new InvalidOperationException("Query type must be specified (Update, Delete or Select).");
            }

            if (_whereClauses.Any())
            {
                sqlBuilder.Append(" WHERE ");
                sqlBuilder.Append(string.Join(" AND ", _whereClauses));
            }

            var sql = sqlBuilder.ToString();

            // Заменяем параметры на их значения
            foreach (var param in _parameters)
            {
                sql = sql.Replace($"{{{param.Key}}}", FormatValue(param.Value));
            }

            return sql;
        }

        /// <summary>
        /// Форматирует значение для вставки в SQL-запрос
        /// </summary>
        /// <param name="value">Значение для форматирования</param>
        /// <returns>Строковое представление значения</returns>
        private string FormatValue(object value)
        {
            if (value == null || value is DBNull)
                return "NULL";

            try
            {
                return value switch
                {
                    string s => $"'{s.Replace("'", "''")}'",
                    DateTime dt => $"'{dt:yyyy-MM-dd HH:mm:ss}'",
                    bool b => b ? "1" : "0",
                    decimal d => d.ToString(CultureInfo.InvariantCulture),
                    float f => f.ToString(CultureInfo.InvariantCulture),
                    double d => d.ToString(CultureInfo.InvariantCulture),
                    byte or sbyte or short or ushort or int or uint or long or ulong => value.ToString()!,
                    _ => value.ToString() ?? "NULL" // На случай, если ToString() вернет null
                };
            }
            catch
            {
                return "NULL"; // Обработка любых неожиданных ошибок
            }
        }

        /// <summary>
        /// Экранирует идентификатор (имя таблицы или поля)
        /// </summary>
        /// <param name="identifier">Идентификатор для экранирования</param>
        /// <returns>Экранированный идентификатор</returns>
        private string EscapeIdentifier(string identifier)
        {
            // Не экранируем звёздочку
            if (identifier == "*") return identifier;

            // Экранируем только если идентификатор не заключён уже в кавычки
            if (identifier.StartsWith("`") && identifier.EndsWith("`"))
                return identifier;

            return $"`{identifier.Replace("`", "``")}`";
        }
    }
}