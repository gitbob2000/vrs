namespace vrs.Schema;

/// <summary>
/// The fuel a vehicle takes.
/// </summary>
public enum FuelType { Petrol, Diesel, Hybrid, Electric }

/// <summary>
/// The current state of the vehicle.
/// </summary>
public enum VehicleState { InService, InMaintainance, Retired }

/// <summary>
/// The stage a booking is at.
/// Booked -> Active -> Completed or Booked -> Cancelled
/// </summary>
public enum RentalState { Booked, Active, Completed, Cancelled }

/// <summary>
/// Loyalty tier for existing customers. Higher tiers get a discount.
/// </summary>
public enum LoyaltyTier { Standard, Silver, Gold }

/// <summary>
/// Driving licence categories. A customer may hold several, so these are bit flags.
/// </summary>
[Flags]
public enum LicenceClass
{
    None = 0,
    A = 1,  // motorbikes
    B = 2,  // cars and small vans
    C1 = 4, // large vans
}

/// <summary>
/// Optional add-ons charged per-day. Bit flags, so a booking can have several.
/// </summary>
[Flags]
public enum RentalExtras
{
    None = 0,
    Gps = 1,
    ChildSeat = 2,
    AdditionalDriver = 4,
    FullInsurance = 8,
}
