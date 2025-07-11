using Microsoft.Extensions.Configuration;
using RabbitMQ.Client;

namespace StatsHubLoader.Infrastructure.RabbitMQ;

public class RabbitMqConfiguration
{
    private readonly string _host;
    private readonly int _port;
    private readonly string _userName;
    private readonly string _password;
    public string QueueName { get; }

    public RabbitMqConfiguration(IConfiguration configuration)
    {
        IConfigurationSection section = configuration.GetSection("RabbitMQ");
        string? p = section["Port"];
        _host = section["Host"] ?? throw new InvalidOperationException("RabbitMQ Host is missing.");
        _userName = section["UserName"] ?? throw new InvalidOperationException("RabbitMQ UserName is missing.");
        _password = section["Password"] ?? throw new InvalidOperationException("RabbitMQ Password is missing.");
        QueueName = section["QueueName"] ?? throw new InvalidOperationException("RabbitMQ QueueName is missing.");
        _port = int.TryParse(section["Port"], out int port) ? port : throw new InvalidOperationException("RabbitMQ Port is invalid.");
    }

    public IConnectionFactory CreateConnectionFactory()
    {
        return new ConnectionFactory
        {
            HostName = _host,
            Port = _port,
            UserName = _userName,
            Password = _password
        };
    }
}