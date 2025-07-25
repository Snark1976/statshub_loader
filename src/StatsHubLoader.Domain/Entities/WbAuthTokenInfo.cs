using System.IdentityModel.Tokens.Jwt;
using JetBrains.Annotations;

namespace StatsHubLoader.Domain.Entities;

[PublicAPI]
public record WbAuthTokenInfo(
    string Token,
    Guid TokenId,
    int OldId,
    Guid SellerId,
    int Property,
    DateTime ValidTo
)
{
    public static WbAuthTokenInfo GetInfo(string key)
    {
        JwtSecurityTokenHandler tokenHandler = new();
        JwtSecurityToken token = tokenHandler.ReadJwtToken(key);
        WbAuthTokenInfo authToken = new(
            Token: key,
            TokenId: new Guid((string)token.Payload["id"]!),
            OldId: (int)token.Payload["oid"]!,
            SellerId: new Guid((string)token.Payload["sid"]!),
            Property: (int)token.Payload["s"],
            ValidTo: token.ValidTo
        );
        return authToken;
    }
};