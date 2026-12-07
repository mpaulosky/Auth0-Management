using System.Text.Encodings.Web;

using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using Mono.Cecil;

namespace Architecture.Tests;

public class AuthenticationHandlerTests
{
	[Fact]
	public void UiTypes_AuthenticationHandlerRule_NoTypeMatches()
	{
		// Arrange
		Types uiTypes = Types.InAssembly(typeof(Program).Assembly);

		// Act
		NetArchTest.Rules.TestResult result = ApplyAuthenticationHandlerRule(uiTypes);

		// Assert
		result.FailingTypeNames.Should().BeNullOrEmpty(
			"an authentication handler in the app could trust request headers and let any Visitor claim a Role, "
			+ "so handlers like TestAuthHandler must stay in the test projects; failing types: {0}",
			string.Join(", ", result.FailingTypeNames ?? []));
	}

	[Fact]
	public void AuthenticationHandlerRule_ClosedGenericHandlerSubclass_FlagsIt()
	{
		// Arrange
		Types fixtureTypes = Types.InAssembly(typeof(AuthenticationHandlerTests).Assembly);

		// Act
		NetArchTest.Rules.TestResult result = ApplyAuthenticationHandlerRule(
			fixtureTypes.That().HaveName(nameof(HeaderTrustingHandler)));

		// Assert
		(result.FailingTypes ?? []).Select(type => type.FullName).Should().Equal(typeof(HeaderTrustingHandler).FullName);
	}

	private static NetArchTest.Rules.TestResult ApplyAuthenticationHandlerRule(Types types) =>
		types.ShouldNot().MeetCustomRule(new AuthenticationHandlerRule()).GetResult();

	private static NetArchTest.Rules.TestResult ApplyAuthenticationHandlerRule(PredicateList types) =>
		types.ShouldNot().MeetCustomRule(new AuthenticationHandlerRule()).GetResult();

	// NetArchTest's Inherit and ImplementInterface compare Cecil definitions and may miss inherited interfaces or closed
	// generic bases, so the rule resolves each type with reflection and walks its base types and interfaces there.
	private sealed class AuthenticationHandlerRule : ICustomRule
	{
		public bool MeetsRule(TypeDefinition type)
		{
			string name = $"{type.FullName.Replace('/', '+')}, {type.Module.Assembly.FullName}";
			Type resolved = Type.GetType(name)
				?? throw new InvalidOperationException($"The type {name} couldn't be resolved, so the rule can't check it.");
			return IsAuthenticationHandler(resolved);
		}

		private static bool IsAuthenticationHandler(Type type)
		{
			if (typeof(IAuthenticationHandler).IsAssignableFrom(type))
			{
				return true;
			}

			for (Type? current = type.BaseType; current is not null; current = current.BaseType)
			{
				if (current.IsGenericType && current.GetGenericTypeDefinition() == typeof(AuthenticationHandler<>))
				{
					return true;
				}
			}

			return false;
		}
	}

	private sealed class HeaderTrustingHandler(
		IOptionsMonitor<AuthenticationSchemeOptions> options,
		ILoggerFactory logger,
		UrlEncoder encoder)
		: AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
	{
		protected override Task<AuthenticateResult> HandleAuthenticateAsync() =>
			Task.FromResult(AuthenticateResult.NoResult());
	}
}
