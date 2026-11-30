using System.Text.RegularExpressions;

namespace vrs.Schema;

/// <summary>A registered renter.</summary>
public class Customer(
    int id,
    string fullName,
    string email,
    DateOnly dateOfBirth,
    LicenceClass licences,
    int loyaltyPoints = 0,
    bool isBlocked = false)
{
    /// <summary>Unique customer number.</summary>
    public int Id { get; } = id;
    /// <summary>Customer's full name. Set through CleanName.</summary>
    public string FullName { get; set; } = CleanName(fullName);
    /// <summary>Contact email, lower case. Set through CleanEmail.</summary>
    public string Email { get; set; } = CleanEmail(email);
    /// <summary>Used to check the customer's age.</summary>
    public DateOnly DateOfBirth { get; } = dateOfBirth;
    /// <summary>Licence categories the customer holds.</summary>
    public LicenceClass Licences { get; set; } = licences;
    /// <summary>Points earned from past rentals.</summary>
    public int LoyaltyPoints { get; set; } = Check.Range(loyaltyPoints, 0, int.MaxValue, "Loyalty points");
    /// <summary>Blocked customers cannot book.</summary>
    public bool IsBlocked { get; set; } = isBlocked;

    /// <summary>
    /// e.g. "#01 Joe Doe".
    /// </summary>
    public override string ToString() => $"#{Id} {FullName}";

    /// <summary>
    /// Trims the name and checks it is not empty and at most 96 characters.
    /// </summary>
    public static string CleanName(string? name) => Check.Text(name, "Full name", 96);

    /// <summary>Lower cases the email and checks it has one; '@', a dot in the domain and no spaces.</summary>
    public static string CleanEmail(string? value)
    {
        string email = Check.Text(value, "Email", 120).ToLowerInvariant();
#pragma warning disable SYSLIB1045
        return !Regex.IsMatch(email, @"^[^@\s]+@[^@\s]+\.[^@\s]+$") 
#pragma warning restore SYSLIB1045
            ? throw new Error($"'{value}' is not a valid email address.") 
            : email;
    }
}
