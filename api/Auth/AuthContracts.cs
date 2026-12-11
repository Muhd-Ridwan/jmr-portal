using System.ComponentModel.DataAnnotations;

namespace api.Auth;

public record LoginRequest(
    [Required, MaxLength(256)] string Identifier,
    [Required, MaxLength(128)] string Password,
    [Required, AllowedValues("admin", "home")] string Portal
);

public record UserDto(int Id, string Name, string Role);

public record SessionDto(string AccessToken, UserDto User);