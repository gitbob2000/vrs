namespace vrs.Schema;

/// <summary>
/// Class of fuel a vehicle takes
/// </summary>
public enum FuelType { Petrol, Diesel, Hybrid, Electric }

/// <summary>
/// The current state of the vehicle.
/// </summary>
public enum VehicleState { InService, InMaintainance, Retired }

/// <summary>
/// The current state flow of a booking.
/// Booked -> Active -> Completed or Booked -> Cancelled
/// </summary>
public enum RentalState { Booked, Active, Completed, Cancelled }

/// <summary>
/// Tier of loyalty for existing customers, may bring benefits.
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
