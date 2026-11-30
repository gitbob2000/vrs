using vrs.Interface;
// ReSharper disable SuggestVarOrType_Elsewhere

namespace vrs.tests;

public class CliTests
{
    [Fact]
    public void No_arguments_means_interactive_with_default_path()
    {
        CliOptions o = CommandLine.Parse([]);
        Assert.Equal(CliCommand.Run, o.Command);
        Assert.Equal(CommandLine.DefaultDataPath, o.DataPath);
        Assert.False(o.SeedDemoData);
    }

    [Fact]
    public void Options_can_appear_in_any_order()
    {
        CliOptions o = CommandLine.Parse(["--data", "x.vrsdb", "export", "--password-env", "PW", "out.csv"]);
        Assert.Equal(CliCommand.Export, o.Command);
        Assert.Equal("x.vrsdb", o.DataPath);
        Assert.Equal("PW", o.PasswordEnvVar);
        Assert.Equal("out.csv", o.ExportPath);
    }

    [Theory]
    [InlineData("--help", CliCommand.Help)]
    [InlineData("-h", CliCommand.Help)]
    [InlineData("help", CliCommand.Help)]
    [InlineData("--version", CliCommand.Version)]
    [InlineData("REPORT", CliCommand.Report)]
    [InlineData("bench", CliCommand.Benchmark)]
    public void Commands_and_aliases(string arg, CliCommand expected) =>
        Assert.Equal(expected, CommandLine.Parse([arg]).Command);

    [Theory]
    [InlineData("frobnicate")]
    [InlineData("--nope")]
    [InlineData("--data")] // missing value
    [InlineData("export")] // missing file
    [InlineData("report", "extra")] // stray argument
    [InlineData("benchmark", "-n", "0")] // out of range
    [InlineData("benchmark", "-n", "abc")]
    public void Bad_arguments_raise_usage_errors(params string[] args) =>
        Assert.Throws<CliUsageError>(() => CommandLine.Parse(args));

    [Fact]
    public void Help_short_circuits_other_errors() =>
        Assert.Equal(CliCommand.Help, CommandLine.Parse(["--help", "--bogus"]).Command);

    [Fact]
    public void App_returns_usage_exit_code_for_bad_arguments() =>
        Assert.Equal(App.ExitUsage, App.Run(["--definitely-not-an-option"]));

    [Fact]
    public void App_returns_not_found_for_report_without_data_file()
    {
        string path = Path.Combine(Path.GetTempPath(), $"missing-{Guid.NewGuid():N}.vrsdb");
        Environment.SetEnvironmentVariable("VRS_TEST_PW", "Secret123!");
        Assert.Equal(App.ExitUsage, App.Run(["report", "--data", path, "--password-env", "VRS_TEST_PW"]));
    }
}

public class ParserTests
{
    private static readonly DateOnly Today = TestData.Today;

    [Theory]
    [InlineData("2026-07-04", 2026, 7, 4)]
    [InlineData("4/7/2026", 2026, 7, 4)]
    [InlineData("today", 2026, 6, 1)]
    [InlineData("TOMORROW", 2026, 6, 2)]
    [InlineData("+10", 2026, 6, 11)]
    [InlineData("-1", 2026, 5, 31)]
    public void Dates_accept_several_formats(string text, int y, int m, int d)
    {
        Assert.Null(Parser.Date(text, Today, out var value));
        Assert.Equal(new DateOnly(y, m, d), value);
    }

    [Theory]
    [InlineData("2026-02-30")]
    [InlineData("next week")]
    [InlineData("+")]
    [InlineData("+999999")]
    public void Bad_dates_explain_the_format(string text)
    {
        string? error = Parser.Date(text, Today, out _);
        Assert.False(string.IsNullOrWhiteSpace(error));
    }

    [Theory]
    [InlineData("42", true, 42)]
    [InlineData("1,500", true, 1500)]
    [InlineData("0", false, 0)]
    [InlineData("2001", false, 0)]
    [InlineData("abc", false, 0)]
    [InlineData("3.5", false, 0)]
    public void Integers_respect_range(string text, bool ok, int value)
    {
        string? error = Parser.Int(text, 1, 2000, out int parsed);
        Assert.Equal(ok, error == null);
        if (ok) Assert.Equal(value, parsed);
    }

    [Theory]
    [InlineData("£42.50", true)]
    [InlineData("42", true)]
    [InlineData("-1", false)]
    [InlineData("forty", false)]
    public void Decimals_allow_currency_symbol(string text, bool ok) =>
        Assert.Equal(ok, Parser.Decimal(text, 0, 1000, out _) == null);

    [Theory]
    [InlineData("-", RentalExtras.None)]
    [InlineData("none", RentalExtras.None)]
    [InlineData("1", RentalExtras.Gps)]
    [InlineData("1,4", RentalExtras.Gps | RentalExtras.FullInsurance)]
    [InlineData("gps childseat", RentalExtras.Gps | RentalExtras.ChildSeat)]
    [InlineData("2, 2", RentalExtras.ChildSeat)]
    public void Flags_parse_names_numbers_and_lists(string text, RentalExtras expected)
    {
        Assert.Null(Parser.Flags(text, out RentalExtras value));
        Assert.Equal(expected, value);
    }

    [Theory]
    [InlineData("9")]
    [InlineData("jetpack")]
    [InlineData("0")]
    public void Unknown_flags_are_rejected(string text) =>
        Assert.NotNull(Parser.Flags(text, out RentalExtras _));

    [Theory]
    [InlineData("2", VehicleState.InMaintenance)]
    [InlineData("retired", VehicleState.Retired)]
    public void Enums_parse_by_number_or_name(string text, VehicleState expected)
    {
        Assert.Null(Parser.Enum(text, out VehicleState value));
        Assert.Equal(expected, value);
    }

    [Theory]
    [InlineData("4")]
    [InlineData("42")]
    [InlineData("broken")]
    public void Enums_reject_out_of_range(string text) =>
        Assert.NotNull(Parser.Enum(text, out VehicleState _));

    [Theory]
    [InlineData("y", true)]
    [InlineData("YES", true)]
    [InlineData("n", false)]
    public void Yes_no(string text, bool expected)
    {
        Assert.Null(Parser.YesNo(text, out bool value));
        Assert.Equal(expected, value);
    }

    [Theory]
    [InlineData("InMaintenance", "In maintenance")]
    [InlineData("Gps", "Gps")]
    [InlineData("C1", "C1")]
    public void Humanize_splits_pascal_case(string input, string expected) =>
        Assert.Equal(expected, Input.Humanise(input));
}

public class TableTests
{
    [Fact]
    public void Columns_align_and_long_cells_are_truncated()
    {
        IReadOnlyList<string> lines = new Table()
            .Column("Name", maxWidth: 6)
            .Column("Qty", rightAlign: true)
            .Row("Apple", "3")
            .Row("Watermelon", "120")
            .Render();

        Assert.Equal("  Name   | Qty", lines[0]);
        Assert.Equal("  Apple  |   3", lines[2]);
        Assert.Equal("  Water... | 120", lines[3]);
        Assert.All(lines, l => Assert.Equal(lines[0].Length, l.Length));
    }

    [Fact]
    public void Row_with_wrong_cell_count_is_a_programming_error() =>
        Assert.Throws<ArgumentException>(() => new Table().Column("A").Row("1", "2"));
}

public class ReportsTests
{
    [Theory]
    [InlineData("plain", "plain")]
    [InlineData("a,b", "\"a,b\"")]
    [InlineData("say \"hi\"", "\"say \"\"hi\"\"\"")]
    [InlineData("=HYPERLINK(\"x\")", "\"'=HYPERLINK(\"\"x\"\")\"")]
    [InlineData("+1", "'+1")]
    public void Csv_fields_are_escaped(string input, string expected) =>
        Assert.Equal(expected, Reports.Csv(input));

    [Fact]
    public void Demo_data_produces_consistent_reports()
    {
        Database db = TestData.DemoDatabase();
        Reports reports = new Reports(db, new Clock(TestData.Today));

        FleetSummary summary = reports.Summary();
        Assert.Equal(10, summary.Vehicles);
        Assert.Equal(2, summary.OnRent);
        Assert.Equal(1, summary.Overdue);
        Assert.Equal(1, summary.InMaintenance);
        Assert.Equal(summary.TotalRevenue, reports.RevenueByCategory().Sum(c => c.Revenue));
        Assert.Equal(reports.RevenueByMonth().Sum(m => m.Revenue),
                     db.Rentals.Values.Where(r => r.State == RentalState.Completed).Sum(r => r.AmountCharged));
        Assert.All(reports.Utilisation(new DateRange(TestData.Today.AddDays(-30), TestData.Today)),
                   u => Assert.InRange(u.Utilisation, 0, 1));
        Assert.Equal("Joe Doe", reports.TopCustomers(1).Single().Customer.FullName);
    }

    [Fact]
    public void Csv_export_has_one_line_per_rental()
    {
        Database db = TestData.DemoDatabase();
        StringWriter writer = new();
        new Reports(db, new Clock(TestData.Today)).ExportRentalsCsv(writer);

        string[] lines = writer.ToString().TrimEnd().Split(Environment.NewLine);
        Assert.Equal(db.Rentals.Count + 1, lines.Length);
        Assert.StartsWith("Id,Status,Vehicle", lines[0]);
        Assert.Contains(lines, l => l.Contains("\"Dave Long\"") || l.Contains("Dave Long"));
    }
}
