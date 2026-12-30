using System.Globalization;
using System.Reflection;
using FluentValidation;
using FluentValidation.Validators;
using Shouldly;

namespace Pnmt.ContractTests;

/// <summary>Les messages des 422 sont affichés sous les champs des interfaces (Guide A7, B4, B6).</summary>
public sealed class ValidationLanguageTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public void No_project_validator_quotes_a_property_name_in_its_messages()
    {
        using var client = factory.CreateClient();

        var quoting = (
            from validator in ProjectValidators()
            from rule in validator.CreateDescriptor().Rules
            from component in rule.Components
            where component.Validator is not IChildValidatorAdaptor
            let message = component.GetUnformattedErrorMessage()
            where message.Contains("{PropertyName}", StringComparison.Ordinal)
            select $"{validator.GetType().Name}.{rule.PropertyName} ({component.Validator.Name}) : {message}").ToList();

        quoting.ShouldBeEmpty();
    }

    [Fact]
    public void A_real_validator_answers_in_french_whatever_the_host_culture()
    {
        using var client = factory.CreateClient();
        var validator = ProjectValidators().Single(v => string.Equals(v.GetType().Name, "CreateUserValidator", StringComparison.Ordinal));
        var commandType = validator.GetType().BaseType!.GetGenericArguments()[0];
        var command = Activator.CreateInstance(commandType, commandType.GetConstructors()[0].GetParameters()
            .Select(parameter => parameter.Name switch
            {
                "Email" => "adresse-invalide",
                "ProviderCompany" => new string('a', 201),
                _ => (object?)null,
            })
            .ToArray())!;
        var previous = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;

            var messages = validator.Validate(new ValidationContext<object>(command)).Errors
                .Select(error => $"{error.PropertyName} : {error.ErrorMessage}");

            messages.ShouldBe(
                [
                    "Email : Adresse de courriel invalide.",
                    "DisplayName : Valeur obligatoire.",
                    "ProviderCompany : 200 caractères au plus.",
                    "RoleAssignments : Valeur obligatoire.",
                ],
                ignoreOrder: true);
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
        }
    }

    private static List<IValidator> ProjectValidators()
    {
        // Tous les assemblies PNMT de l'hôte, comme les tests d'architecture : un nouveau module est couvert d'office.
        var validators = (
            from path in Directory.EnumerateFiles(AppContext.BaseDirectory, "Pnmt.*.dll")
            let name = Path.GetFileNameWithoutExtension(path)
            where !name.EndsWith("Tests", StringComparison.Ordinal)
            from type in Assembly.Load(new AssemblyName(name)).GetTypes()
            where !type.IsAbstract && type.IsAssignableTo(typeof(IValidator))
            let arguments = type.GetConstructors().Single().GetParameters()
                .Select(parameter => parameter.ParameterType == typeof(TimeProvider)
                    ? (object)TimeProvider.System
                    : throw new InvalidOperationException($"{type.Name} : dépendance non prévue."))
                .ToArray()
            select (IValidator)Activator.CreateInstance(type, arguments)!).ToList();

        validators.ShouldNotBeEmpty();
        return validators;
    }
}
