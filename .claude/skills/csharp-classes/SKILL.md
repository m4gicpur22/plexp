---
name: csharp-classes
description: How to design C# classes in this repo (infra and API), following SOLID and dependency injection. Use when adding, splitting or refactoring a C# class.
---

# C# classes

`infra/` is the working example: `PlexpStack.cs` connects the parts, and `infra/Components/` holds them.

## Structure

- Put every class, record, interface and enum in its own file, named after the type. Don't nest one type inside another.
- Give the class one job you can state in a one-line `<summary>`. If you need "and" between unrelated things, split it.
- Put fixed values that several classes share in `Constants.cs`. Give a group of related values its own static class and file, such as `RoleIds.cs`. A value only one class uses stays in that class. A value that differs per environment is configuration, not a constant.
- Give variables names that say what they hold. Don't assign to `_`.

## Dependency injection

- Take everything a class needs through its constructor. Don't create another service, read configuration or use static state inside it.
- Pass the narrowest thing that works: a value or one property rather than a whole settings object.
- Connect classes in one place. In `infra/` that is `PlexpStack.cs`, using plain `new`. Don't add a DI container there: Pulumi creates a resource when its class is constructed, and a container would skip any class that nothing asks for. In the API, use ASP.NET Core's built-in container in `Program.cs`.

## SOLID

- **Single responsibility:** one reason to change per class.
- **Open/closed:** add behavior with a new class or method rather than a flag or `switch` in an existing one. For example, a new kind of access is a new `Allow...` method on the resource that owns it.
- **Liskov substitution:** a subclass must work wherever its base does. Prefer composition to inheritance.
- **Interface segregation:** keep interfaces small, with only what the caller uses.
- **Dependency inversion:** depend on an interface where there is a second implementation or a test needs a fake, such as anything that calls a database, the network or the clock. Don't add an interface that has one implementation and no such need.

## Visibility

- Keep fields `private readonly`, and expose only what other classes need.
- Put an operation on the class that owns the data. Callers ask `SecretStore` to allow access; they don't read its vault ID and do it themselves.

## Before finishing

- In `infra/`, run `dotnet build` and `pulumi preview`. A refactor must show no resource changes, so keep each resource's Pulumi name (its first argument) the same.
- In the API, run the tests.
