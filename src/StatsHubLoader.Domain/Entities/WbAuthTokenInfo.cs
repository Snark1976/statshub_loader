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
            ? sellerNameElement.GetString() ?? "Unknown" : "Unknown";
        
        WbAuthTokenInfo authToken = new(
            Token: sellerTask.ApiKey,
            SellerName: sellerName,
            TokenId: new Guid((string)token.Payload["id"]!),
            OldId: (int)token.Payload["oid"]!,
            SellerId: new Guid((string)token.Payload["sid"]!),
            Property: (int)token.Payload["s"],
            ValidTo: token.ValidTo
        );
        return authToken;
    }
};