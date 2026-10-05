namespace vrs.Schema;

/// <summary>One line of a price breakdown. A negative amount is a discount.</summary>
public record PriceLine(string Description, decimal Amount);

/// <summary>An itemised price, fixed when the rental is booked.</summary>
public record PriceQuote(int Days, List<PriceLine> Lines, decimal Subtotal, decimal Tax, decimal Total);

/// <summary>One entry in the activity log.</summary>
public record AuditEntry(DateTimeOffset At, string Action, string Details);

/// <summary>A booking of one vehicle by one customer.</summary>
public class Rental(
    int id,
    string vehicleRegistration,
    int customerId,
    DateRange period,
    RentalExtras extras,
    PriceQuote quote,
    DateTimeOffset bookedAt)
{
    /// <summary>Unique rental number.</summary>
    public int Id { get; } = id;
    /// <summary>Registration of the rented vehicle.</summary>
    public string VehicleRegistration { get; } = vehicleRegistration;
    /// <summary>Id of the customer who booked.</summary>
    public int CustomerId { get; } = customerId;
    /// <summary>Days the vehicle is booked for.</summary>
    public DateRange Period { get; } = period;
    /// <summary>Add-ons chosen for this booking.</summary>
    public RentalExtras Extras { get; } = extras;
    /// <summary>Price agreed at booking time.</summary>
    public PriceQuote Quote { get; } = quote;
    /// <summary>When the booking was made.</summary>
    public DateTimeOffset BookedAt { get; } = bookedAt;

    /// <summary>Where the rental is in its lifecycle.</summary>
    public RentalState State { get; set; } = RentalState.Booked;
    /// <summary>Day the vehicle was collected, or null if not yet.</summary>
    public DateOnly? PickedUpOn { get; set; }
    /// <summary>Day the vehicle came back, or null if not yet.</summary>
    public DateOnly? ReturnedOn { get; set; }
    /// <summary>Odometer reading at pick-up.</summary>
    public int? StartOdometer { get; set; }
    /// <summary>Odometer reading at return.</summary>
    public int? EndOdometer { get; set; }
    /// <summary>Final amount charged to the customer.</summary>
    public decimal AmountCharged { get; set; }
}
