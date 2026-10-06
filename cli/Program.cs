using vrs.Logic;
using vrs.Schema;

// Quick check of the pricing rules.
Car car = new("AB21 CDE", "Toyota", "Corolla", 2021, FuelType.Hybrid, 42m, seats: 5);
Customer customer = new(1, "Joe Doe", "Joe@example.com", new DateOnly(1985, 06, 12), LicenceClass.B);
DateRange period = DateRange.FromDays(DateOnly.FromDateTime(DateTime.Today), 7);

PriceQuote quote = new Pricing().Quote(car, customer, period, RentalExtras.Gps);
Console.WriteLine($"{car} for {customer}, {period}");
foreach (PriceLine line in quote.Lines)
    Console.WriteLine($"  {line.Description,-45} {line.Amount,10:N2}");
Console.WriteLine($"  {"Subtotal",-45} {quote.Subtotal,10:N2}");
Console.WriteLine($"  {"VAT",-45} {quote.Tax,10:N2}");
Console.WriteLine($"  {"Total",-45} {quote.Total,10:N2}");