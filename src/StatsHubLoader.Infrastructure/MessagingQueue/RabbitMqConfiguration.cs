using Microsoft.Extensions.Configuration;
using RabbitMQ.Client;

namespace StatsHubLoader.Infrastructure.MessagingQueue;

public class RabbitMqConfiguration
{
    private readonly string _host;
    private readonly int _port;
    private readonly string _userName;
    private readonly string _password;
    public string QueueName { get; }

    public RabbitMqConfiguration(IConfiguration configuration)
    {
        IConfigurationSection section = configuration.GetSection("MessagingQueue");
        string? p = section["Port"];
        _host = section["Host"] ?? throw new InvalidOperationException("MessagingQueue Host is missing.");
        _userName = section["UserName"] ?? throw new InvalidOperationException("MessagingQueue UserName is missing.");
        _password = section["Password"] ?? throw new InvalidOperationException("MessagingQueue Password is missing.");
        QueueName = section["QueueName"] ?? throw new InvalidOperationException("MessagingQueue QueueName is missing.");
        _port = int.TryParse(section["Port"], out int port) ? port : throw new InvalidOperationException("MessagingQueue Port is invalid.");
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