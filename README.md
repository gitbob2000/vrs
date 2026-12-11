# VRS - Vehicle Rental System

A simple C# console application for running a small vehicle rental business. It manages a fleet of cars, motorbikes and vans, a customer register, and the full booking lifecycle (book -> pick up -> return, or cancel before pick-up), with itemised pricing, reports and CSV export.
All data is kept in a single encrypted, password-protected file.

## Features

- **Interactive menus**; rental desk, fleet, customers, reports and settings.
- **Bookings**; quotes, booking, pick-up, return and cancellation.
- **Pricing rules**; age and licence checks, discounts, extras, tax, and late and mileage fees.
- **Fast availability checks**; an index finds booking clashes without scanning every rental.
- **Reports**; dashboard, revenue, fleet utilisation, top customers and an activity log.
- **Secure storage**; an encrypted data file that detects tampering, with crash-safe saves and a backup.

## Requirements

- [.NET 10.0 SDK or newer](https://dotnet.microsoft.com/en-us/download/dotnet/10.0) (also runs on newer .NET runtimes)

## Getting started

```sh
# Build everything
dotnet build

# Run the interactive app, filling a newly created data file with sample data
dotnet run --project cli -- --demo
```

On the first run you will be asked to choose a master password with at least; 8 characters, mixed letters with digits or symbols. The password encrypts all data and **cannot be recovered**. If it is lost, the data is lost too.

By default, the data file is stored in per-user application data folder (`vrs/rentals.vrsdb`).
Use `--data <path>` to choose another location.

## Command-line usage

```
vrs [command] [options]
```

| Command             | Description                                                   |
|---------------------|---------------------------------------------------------------|
| `run`               | Start the interactive application (default)                   |
| `report`            | Print a fleet and revenue summary, then exit                  |
| `export <file.csv>` | Export all rentals to a CSV file                              |
| `verify`            | Check that the data file is intact and the password is correct |
| `benchmark`         | Compare indexed vs naive availability search                 |
| `help`              | Show help                                                     |
| `version`           | Show the version                                              |

| Option                  | Description                                                    |
|-------------------------|----------------------------------------------------------------|
| `-d, --data <path>`     | Data file to use (default: per-user app data folder)           |
| `--demo`                | Fill a newly created data file with sample data (`run` only)   |
| `--password-env <VAR>`  | Read the master password from environment variable `VAR`, for scripts and CI (otherwise you are prompted) |
| `-n, --size <N>`        | Number of rentals for `benchmark` (default 10000)              |

### Examples

```sh
vrs --demo
vrs report --data ./shop.vrsdb
VRS_PASSWORD=secret123 vrs export rentals.csv --password-env VRS_PASSWORD
vrs benchmark --size 100000
```

When running through `dotnet run`, put the arguments after `--`, for example
`dotnet run --project cli -- report`.

### Exit codes

| Code | Meaning                                  |
|------|------------------------------------------|
| 0    | Success                                  |
| 1    | Runtime error                            |
| 2    | Bad arguments                            |
| 3    | Wrong password, or the file was tampered with |

## Project structure

```
cli/            The console app
  Interface/    Console input and output
  Logic/        Business logic
  Schema/       Data types
  Screens/      Menu screens
  Storage/      Encrypted data file
  Tools/        Demo data and benchmark
tests/          Unit tests
```

## Running tests

```sh
dotnet test
```

The tests cover the schema, pricing, rental service, availability index, binary format, save file (encryption, tamper detection and backups), and the CLI, parser, tables and reports.

## License

[MIT](LICENSE)
