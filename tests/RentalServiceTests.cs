using static vrs.tests.TestData.World;
// ReSharper disable SuggestVarOrType_Elsewhere

namespace vrs.tests;

public class RentalServiceTests
{
    private readonly TestData.World _w = new();

    // booking rules //

    [Fact]
    public void Booking_stores_quote_and_blocks_the_dates()
    {
        Customer c = _w.AddCustomer();
        Vehicle car = _w.AddCar();
        Rental rental = _w.Service.Book(c.Id, car.Registration, Days(1, 3));

        Assert.Equal(RentalState.Booked, rental.State);
        Assert.Equal(187.20m, rental.Quote.Total);
        Error ex = Assert.Throws<Error>(() => _w.Service.Book(c.Id, car.Registration, Days(2, 1)));
        Assert.Contains("already booked", ex.Message);
    }

    [Fact]
    public void Back_to_back_bookings_are_allowed()
    {
        Customer c = _w.AddCustomer();
        Vehicle car = _w.AddCar();
        _w.Service.Book(c.Id, car.Registration, Days(0, 3));
        Rental second = _w.Service.Book(c.Id, car.Registration, Days(3, 2));
        Assert.Equal(2, second.Id);
    }

    [Fact]
    public void Registration_lookup_accepts_any_case() =>
        Assert.NotNull(_w.Service.Book(_w.AddCustomer().Id, _w.AddCar("AB12 CDE").Registration.ToLowerInvariant(), Days(0, 1)));

    [Fact]
    public void Price_is_locked_at_booking_time()
    {
        Customer c = _w.AddCustomer();
        Vehicle car = _w.AddCar();
        Rental rental = _w.Service.Book(c.Id, car.Registration, Days(1, 3));
        _w.Service.UpdateDailyRate(car.Registration, 400m);
        Assert.Equal(187.20m, rental.Quote.Total);
    }

    [Fact]
    public void Customer_needs_the_right_licence()
    {
        Customer c = _w.AddCustomer(licences: LicenceClass.B);
        Vehicle bike = _w.Service.AddVehicle(TestData.Bike());
        Error ex = Assert.Throws<Error>(() => _w.Service.Book(c.Id, bike.Registration, Days(0, 2)));
        Assert.Contains("licence", ex.Message);
    }

    [Fact]
    public void Blocked_customers_cannot_book()
    {
        Customer c = _w.AddCustomer();
        _w.Service.UpdateCustomer(c.Id, blocked: true);
        Assert.Throws<Error>(() => _w.Service.Book(c.Id, _w.AddCar().Registration, Days(0, 2)));
    }

    [Theory]
    [InlineData(VehicleState.InMaintenance)]
    [InlineData(VehicleState.Retired)]
    public void Vehicles_out_of_service_cannot_be_booked(VehicleState state)
    {
        Vehicle car = _w.AddCar();
        _w.Service.SetVehicleState(car.Registration, state);
        Assert.Throws<Error>(() => _w.Service.Book(_w.AddCustomer().Id, car.Registration, Days(0, 2)));
    }

    [Theory]
    [InlineData(-1, 2)] // in the past
    [InlineData(0, Rules.MaxRentalDays + 1)] // too long
    [InlineData(Rules.MaxDaysInAdvance + 1, 1)] // too far ahead
    public void Booking_window_is_enforced(int startOffset, int days) =>
        Assert.Throws<Error>(() => _w.Service.Book(_w.AddCustomer().Id, _w.AddCar().Registration, Days(startOffset, days)));

    [Fact]
    public void Unknown_ids_give_friendly_errors()
    {
        Error ex = Assert.Throws<Error>(() => _w.Service.Book(999, "NOPE 1", Days(0, 1)));
        Assert.Contains("not found", ex.Message);
    }

    [Fact]
    public void Quote_does_not_book()
    {
        Customer c = _w.AddCustomer();
        Vehicle car = _w.AddCar();
        _w.Service.Quote(c.Id, car.Registration, Days(0, 3));
        Assert.Empty(_w.Db.Rentals);
        Assert.NotNull(_w.Service.Book(c.Id, car.Registration, Days(0, 3)));
    }

    // lifecycle //
    
    [Fact]
    public void Full_lifecycle_with_late_return_and_excess_mileage()
    {
        Customer c = _w.AddCustomer();
        Vehicle car = _w.AddCar();
        Rental rental = _w.Service.Book(c.Id, car.Registration, Days(0, 3));

        _w.Service.PickUp(rental.Id);
        Assert.Equal(RentalState.Active, rental.State);
        Assert.Equal(10_000, rental.StartOdometer);

        _w.Clock.AdvanceDays(5); // 2 days late
        Assert.True(Rules.IsOverdue(rental, _w.Clock.Today));

        // 5 days * 250 km allowance = 1250 free; drove 1400 -> 150 excess
        ReturnSummary summary = _w.Service.Return(rental.Id, 11_400);

        Assert.Equal(2, summary.LateDays);
        Assert.Equal(144m, summary.LateFee); // 40 * 1.5 * 2 * 1.2
        Assert.Equal(150, summary.ExcessKm);
        Assert.Equal(45m, summary.MileageFee); // 150 * 0.25 * 1.2
        Assert.Equal(187.20m + 144m + 45m, summary.TotalCharged);
        Assert.Equal(RentalState.Completed, rental.State);
        Assert.Equal(11_400, car.Odometer);
        Assert.Equal(376, c.LoyaltyPoints);
        Assert.Empty(_w.Service.ListRentals(RentalState.Active));
    }

    [Fact]
    public void Cannot_pick_up_before_start_date()
    {
        Rental rental = _w.Service.Book(_w.AddCustomer().Id, _w.AddCar().Registration, Days(2, 3));
        Assert.Throws<Error>(() => _w.Service.PickUp(rental.Id));
    }

    [Fact]
    public void Cannot_pick_up_while_previous_renter_is_overdue()
    {
        Customer c = _w.AddCustomer();
        Vehicle car = _w.AddCar();
        Rental first = _w.Service.Book(c.Id, car.Registration, Days(0, 2));
        _w.Service.PickUp(first.Id);
        Rental second = _w.Service.Book(c.Id, car.Registration, Days(2, 2));

        _w.Clock.AdvanceDays(2);
        Error ex = Assert.Throws<Error>(() => _w.Service.PickUp(second.Id));
        Assert.Contains("not been returned", ex.Message);
    }

    [Fact]
    public void Overdue_vehicle_is_not_offered_for_today()
    {
        Customer c = _w.AddCustomer();
        Vehicle car = _w.AddCar();
        _w.Service.PickUp(_w.Service.Book(c.Id, car.Registration, Days(0, 1)).Id);
        _w.Clock.AdvanceDays(3);

        List<Vehicle> free = _w.Service.SearchVehicles(new VehicleFilter { FreeFor = DateRange.FromDays(_w.Clock.Today, 1) });
        Assert.Empty(free);
    }

    [Fact]
    public void Odometer_at_return_cannot_be_lower_than_at_pick_up()
    {
        Rental rental = _w.Service.Book(_w.AddCustomer().Id, _w.AddCar().Registration, Days(0, 1));
        _w.Service.PickUp(rental.Id);
        Assert.Throws<Error>(() => _w.Service.Return(rental.Id, 9_000));
        Assert.Equal(RentalState.Active, rental.State); // nothing changed
    }

    [Fact]
    public void Invalid_transitions_are_rejected()
    {
        Rental rental = _w.Service.Book(_w.AddCustomer().Id, _w.AddCar().Registration, Days(0, 1));
        Assert.Throws<Error>(() => _w.Service.Return(rental.Id, 20_000)); // not picked up
        _w.Service.Cancel(rental.Id);
        Assert.Throws<Error>(() => _w.Service.PickUp(rental.Id));
        Assert.Throws<Error>(() => _w.Service.Cancel(rental.Id));
    }

    [Fact]
    public void Cancelling_frees_the_vehicle_and_charges_late_fee_when_close()
    {
        Customer c = _w.AddCustomer();
        Vehicle car = _w.AddCar();
        Rental early = _w.Service.Book(c.Id, car.Registration, Days(10, 3));
        Assert.Equal(0m, _w.Service.Cancel(early.Id));

        Rental late = _w.Service.Book(c.Id, car.Registration, Days(1, 3));
        Assert.Equal(62.40m, _w.Service.Cancel(late.Id));
        Assert.Equal(RentalState.Cancelled, late.State);
        Assert.NotNull(_w.Service.Book(c.Id, car.Registration, Days(1, 3)));
    }

    // fleet & customers //

    [Fact]
    public void Cannot_retire_vehicle_with_open_bookings()
    {
        Vehicle car = _w.AddCar();
        _w.Service.Book(_w.AddCustomer().Id, car.Registration, Days(5, 2));
        Assert.Throws<Error>(() => _w.Service.SetVehicleState(car.Registration, VehicleState.Retired));
    }

    [Fact]
    public void Odometer_cannot_go_backwards_on_return()
    {
        Vehicle car = _w.AddCar();
        Rental rental = _w.Service.Book(_w.AddCustomer().Id, car.Registration, Days(0, 1));
        _w.Service.PickUp(rental.Id);
        Error ex = Assert.Throws<Error>(() => _w.Service.Return(rental.Id, 9_999));
        Assert.Contains("below", ex.Message);
        Assert.Equal(10_000, car.Odometer);
    }

    [Fact]
    public void Daily_rate_changes_are_checked()
    {
        Vehicle car = _w.AddCar();
        Assert.Throws<Error>(() => _w.Service.UpdateDailyRate(car.Registration, 0m));
        Assert.Equal(40m, car.DailyRate);
    }

    [Fact]
    public void Bad_customer_update_changes_nothing()
    {
        Customer c = _w.AddCustomer("Bob Smith");
        Assert.Throws<Error>(() => _w.Service.UpdateCustomer(c.Id, fullName: "New Name", email: "not-an-email"));
        Assert.Equal("Bob Smith", c.FullName);
    }

    [Fact]
    public void Retired_vehicle_state_is_final()
    {
        Vehicle car = _w.AddCar();
        _w.Service.SetVehicleState(car.Registration, VehicleState.Retired);
        Assert.Throws<Error>(() => _w.Service.SetVehicleState(car.Registration, VehicleState.InService));
    }

    [Fact]
    public void Failed_registration_does_not_use_up_an_id()
    {
        Assert.Throws<Error>(() => _w.AddCustomer(age: 18));
        Assert.Equal(1, _w.AddCustomer().Id);
    }

    [Fact]
    public void Duplicate_vehicle_and_email_are_rejected()
    {
        _w.AddCar("SAME 1");
        Assert.Throws<Error>(() => _w.AddCar("same 1"));
        _w.AddCustomer("Bob Smith");
        Assert.Throws<Error>(() => _w.Service.RegisterCustomer("Other", "BOB.SMITH@example.com", new DateOnly(1980, 1, 1), LicenceClass.B));
    }

    [Theory]
    [InlineData(20)]
    [InlineData(-1)]
    public void Customers_must_be_of_age(int age) =>
        Assert.Throws<Error>(() => _w.AddCustomer(age: age));

    [Fact]
    public void Search_filters_and_sorts()
    {
        _w.AddCar("CHEAP 1", 20m);
        _w.AddCar("PRICY 1", 90m);
        _w.Service.AddVehicle(TestData.Van());

        List<Vehicle> cars = _w.Service.SearchVehicles(new VehicleFilter { Category = "car", SortBy = VehicleSort.PriceHighToLow });
        Assert.Equal(["PRICY 1", "CHEAP 1"], cars.Select(v => v.Registration));
        Assert.Single(_w.Service.SearchVehicles(new VehicleFilter { MaxDailyPrice = 25m }));
        Assert.Single(_w.Service.SearchVehicles(new VehicleFilter { Text = "transit" }));
    }

    [Fact]
    public void Every_change_calls_OnChange_and_is_logged()
    {
        int changes = 0;
        _w.Service.OnChange = () => changes++;
        Customer c = _w.AddCustomer();
        Vehicle car = _w.AddCar();
        _w.Service.Book(c.Id, car.Registration, Days(0, 1));

        Assert.Equal(3, changes);
        Assert.Equal(["customer.add", "vehicle.add", "rental.book"], _w.Db.Audit.Select(a => a.Action));
    }

    [Fact]
    public void Failed_operations_change_nothing()
    {
        int changes = 0;
        _w.Service.OnChange = () => changes++;
        Assert.Throws<Error>(() => _w.Service.Book(1, "X", Days(0, 1)));
        Assert.Equal(0, changes);
        Assert.Empty(_w.Db.Audit);
    }
}
