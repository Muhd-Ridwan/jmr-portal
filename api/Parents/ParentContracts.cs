using System.ComponentModel.DataAnnotations;

namespace api.Parents;

public record RegisterParentRequest(
    [Required, MaxLength(255)] string Name,
    [EmailAddress, MaxLength(256)] string? Email,
    [Required, MaxLength(20)] string Phone,
    [MaxLength(500)] string? Address,
    [MaxLength(5)] List<string>? ExtraPhones,
    [Required, MaxLength(10)] List<NewChild> Children
);

public record NewChild(
    [Required, MaxLength(255)] string Name,
    DateOnly? DateOfBirth,
    [Required, MinLength(1)] List<NewChildService> Services
);

public record NewChildService(int ServiceTypeId, bool StartsThisMonth);


public record ParentSummary(int Id, string Name, string? Phone, string? Email, bool Activated, List<string> Children);

public record ServiceTypeDto(int Id, string Name, decimal MonthlyFee, decimal RegistrationFee, string? ExclusiveGroup);

