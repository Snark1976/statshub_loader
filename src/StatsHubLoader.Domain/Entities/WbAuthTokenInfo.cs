using System.IdentityModel.Tokens.Jwt;
using System.Text.Json;
using JetBrains.Annotations;

namespace StatsHubLoader.Domain.Entities;

[PublicAPI]
public record WbAuthTokenInfo(
    string Token,
    string SellerName,
    Guid TokenId,
    int OldId,
    Guid SellerId,
    int Property,
    DateTime ValidTo
)
{
    public static WbAuthTokenInfo GetInfo(SellerTask sellerTask)
    {
        JwtSecurityTokenHandler tokenHandler = new();
        JwtSecurityToken token = tokenHandler.ReadJwtToken(sellerTask.ApiKey);

        using JsonDocument document = JsonDocument.Parse(sellerTask.Metadata!);
        string sellerName = document.RootElement.TryGetProperty("SellerName", out JsonElement sellerNameElement)
            ? sellerNameElement.GetString() ?? "Unknown"
            : "Unknown";

        WbAuthTokenInfo authToken = new(
            sellerTask.ApiKey,
            sellerName,
            new Guid((string)token.Payload["id"]!),
            (int)token.Payload["oid"]!,
            new Guid((string)token.Payload["sid"]!),
            (int)token.Payload["s"],
            token.ValidTo
        );
        return authToken;
    }
}