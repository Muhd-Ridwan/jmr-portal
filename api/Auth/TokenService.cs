using System.Security.Claims;
using System.Text;
using api.Data;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace api.Auth;

public class TokenService(IConfiguration config)
{
    public string CreateAccessToken(AppUser user, string role)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(config["Jwt:Key"]!));

        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = config["Jwt:Issuer"],
            Audience = config["Jwt:Audience"],
            Subject = new ClaimsIdentity(
                [
                    new Claim("sub", user.Id.ToString()),
                    new Claim("name", user.Name),
                    new Claim("role", role),
                ]),
            Expires = DateTime.UtcNow.AddMinutes(config.GetValue("Jwt:AccessTokenMinutes", 15)),
            SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256),
        };

        return new JsonWebTokenHandler().CreateToken(descriptor);
    }
}
