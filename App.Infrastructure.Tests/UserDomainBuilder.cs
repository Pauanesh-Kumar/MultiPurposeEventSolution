using App.Domain.Entities;
using Bogus;

namespace App.Infrastructure.Tests.Repositories.Builders;

public class UserDomainBuilder
{
    private readonly Faker<UserDomain> _faker;

    public UserDomainBuilder()
    {
        _faker = new Faker<UserDomain>()
            .RuleFor(u => u.Id, f => f.Random.Int(1, 1000000))
            .RuleFor(u => u.Name, f => f.Person.FullName)
            .RuleFor(u => u.Email, f => f.Internet.Email().ToLower())
            .RuleFor(u => u.Password, f => f.Internet.Password(12, true,@"\\w","pk"))
            .RuleFor(u => u.PhoneNumber, f => f.Phone.PhoneNumber("##########"))
            .RuleFor(u => u.UserRoles, f => new List<string> { "User", "Customer", "Admin" });
    }

    public UserDomain Build() => _faker.Generate();

    public List<UserDomain> Build(int count) => _faker.Generate(count);

    // Fluent configuration methods
    public UserDomainBuilder WithId(int id)
    {
        _faker.RuleFor(u => u.Id, id);
        return this;
    }

    public UserDomainBuilder WithEmail(string email)
    {
        _faker.RuleFor(u => u.Email, email.ToLower());
        return this;
    }

    public UserDomainBuilder WithName(string name)
    {
        _faker.RuleFor(u => u.Name, name);
        return this;
    }

    public UserDomainBuilder WithRoles(params string[] roles)
    {
        _faker.RuleFor(u => u.UserRoles, roles.ToList());
        return this;
    }

    public UserDomainBuilder AsAdmin()
    {
        _faker.RuleFor(u => u.UserRoles, new List<string> { "Admin" });
        return this;
    }
}