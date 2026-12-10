// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     AuthenticationHandlerTests.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  Architecture.Tests
// =============================================

using System.Text;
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
		NetArchTest.Rules.TestResult result = ApplyAuthenticationHandlerRule(uiTypes.ShouldNot());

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
			fixtureTypes.That().MeetCustomRule(new FullNameRule(typeof(HeaderTrustingHandler))).ShouldNot());

		// Assert
		(result.FailingTypes ?? []).Select(type => type.FullName).Should().Equal(typeof(HeaderTrustingHandler).FullName);
	}

	[Theory]
	[InlineData("Fixtures.Ou,ter/Inner", @"Fixtures.Ou\,ter+Inner")]
	[InlineData("Fixtures.Outer/In,ner", @"Fixtures.Outer+In\,ner")]
	[InlineData("Fixtures.Outer/In[ner", @"Fixtures.Outer+In\[ner")]
	[InlineData("Fixtures.Outer/In]ner", @"Fixtures.Outer+In\]ner")]
	[InlineData("Fixtures.Outer/In&ner", @"Fixtures.Outer+In\&ner")]
	[InlineData("Fixtures.Outer/In*ner", @"Fixtures.Outer+In\*ner")]
	[InlineData("Fixtures.Outer/In+ner", @"Fixtures.Outer+In\+ner")]
	[InlineData(@"Fixtures.Outer/In\ner", @"Fixtures.Outer+In\\ner")]
	[InlineData("Fixtures.Outer/Inner", "Fixtures.Outer+Inner")]
	public void ToReflectionName_CecilNameWithSpecialCharacter_EscapesItAndJoinsNestedTypesWithPlus(
		string cecilFullName,
		string expected)
	{
		// Arrange
		ArgumentNullException.ThrowIfNull(cecilFullName);

		// Act
		string reflectionName = AuthenticationHandlerRule.ToReflectionName(cecilFullName);

		// Assert
		reflectionName.Should().Be(expected);
	}

	private static NetArchTest.Rules.TestResult ApplyAuthenticationHandlerRule(Conditions conditions) =>
		conditions.MeetCustomRule(new AuthenticationHandlerRule()).GetResult();

	// NetArchTest's Inherit and ImplementInterface compare Cecil definitions and may miss inherited interfaces or closed
	// generic bases, so the rule resolves each type with reflection and walks its base types and interfaces there.
	internal sealed class AuthenticationHandlerRule : ICustomRule
	{
		public bool MeetsRule(TypeDefinition type)
		{
			string name = $"{ToReflectionName(type.FullName)}, {type.Module.Assembly.FullName}";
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

		// Cecil writes a type's full name unescaped and separates nested types with '/', but Type.GetType reads an
		// assembly-qualified name, where ',', '[', ']', '&', '*', '+' and '\' are special. Escaping each nested segment
		// before joining them with '+' resolves even a type whose name holds one of those characters.
		internal static string ToReflectionName(string cecilFullName) =>
			string.Join('+', cecilFullName.Split('/').Select(EscapeSegment));

		private static string EscapeSegment(string segment)
		{
			StringBuilder escaped = new(segment.Length);
			foreach (char character in segment)
			{
				if (character is ',' or '[' or ']' or '&' or '*' or '+' or '\\')
				{
					escaped.Append('\\');
				}

				escaped.Append(character);
			}

			return escaped.ToString();
		}
	}

	// NetArchTest.Rules has no full-name predicate, and HaveName matches the simple name, which a same-named type
	// elsewhere in the assembly would share. Cecil separates nested types with '/' where reflection uses '+'.
	private sealed class FullNameRule(Type fixture) : ICustomRule
	{
		private readonly string _fullName = fixture.FullName
			?? throw new ArgumentException("The type has no full name, so it can't be selected by one.", nameof(fixture));

		public bool MeetsRule(TypeDefinition type) => type.FullName.Replace('/', '+') == _fullName;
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
