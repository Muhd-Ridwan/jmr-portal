using System.ComponentModel.DataAnnotations;

namespace api.Auth;

public record ActivationRequest([Required, MaxLength(256)] string Identifier);

public record ActivationVerify(
    [Required, MaxLength(256)] string Identifier,
    [Required, RegularExpression(@"^\d{6}$")] string Code);

public record ActivationPassword(
    [Required, MaxLength(256)] string Identifier,
    [Required, RegularExpression(@"^\d{6}$")] string Code,
    [Required, MaxLength(128)] string Password);