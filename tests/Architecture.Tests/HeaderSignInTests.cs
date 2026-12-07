using System.Reflection;
using System.Security.Claims;
using System.Text;

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;

using Mono.Cecil;
using Mono.Cecil.Cil;

namespace Architecture.Tests;

public class HeaderSignInTests
{
	[Fact]
	public void UiTypes_HeaderSignInRule_NoTypeMatches()
	{
		// Arrange
		Types uiTypes = Types.InAssembly(typeof(Program).Assembly);

		// Act
		NetArchTest.Rules.TestResult result = ApplyHeaderSignInRule(uiTypes.ShouldNot());

		// Assert
		result.FailingTypeNames.Should().BeNullOrEmpty(
			"code that sets HttpContext.User, or a claims transformation or middleware that reads request headers, "
			+ "could sign a caller in from headers and let any Visitor claim a Role; failing types: {0}",
			string.Join(", ", result.FailingTypeNames ?? []));
	}

	[Theory]
	[InlineData(typeof(HeaderReadingClaimsTransformation))]
	[InlineData(typeof(HeaderReadingMiddleware))]
	[InlineData(typeof(HeaderSignInConventionMiddleware))]
	[InlineData(typeof(LambdaUserAssigner))]
	public void HeaderSignInRule_HeaderSignInFixture_FlagsIt(Type fixture)
	{
		// Arrange
		ArgumentNullException.ThrowIfNull(fixture);
		Types fixtureTypes = Types.InAssembly(typeof(HeaderSignInTests).Assembly);

		// Act
		NetArchTest.Rules.TestResult result = ApplyHeaderSignInRule(
			fixtureTypes.That().MeetCustomRule(new FullNameRule(fixture)).ShouldNot());

		// Assert
		(result.FailingTypes ?? []).Select(type => type.FullName).Should().Equal(fixture.FullName);
	}

	[Fact]
	public void HeaderSignInRule_ClaimsTransformationWithoutHeaderRead_DoesNotFlagIt()
	{
		// Arrange
		Types fixtureTypes = Types.InAssembly(typeof(HeaderSignInTests).Assembly);

		// Act
		NetArchTest.Rules.TestResult result = ApplyHeaderSignInRule(
			fixtureTypes.That().MeetCustomRule(new FullNameRule(typeof(ClaimAddingTransformation))).ShouldNot());

		// Assert
		result.FailingTypeNames.Should().BeNullOrEmpty(
			"a claims transformation that reads no request header and sets no HttpContext.User can't sign anyone in");
	}

	private static NetArchTest.Rules.TestResult ApplyHeaderSignInRule(Conditions conditions) =>
		conditions.MeetCustomRule(new HeaderSignInRule()).GetResult();

	// A type meets this rule when it could sign a caller in from request headers. The IL scan covers the type's nested
	// types too, since the compiler moves the bodies of lambdas, closures and async methods into nested types.
	private sealed class HeaderSignInRule : ICustomRule
	{
		public bool MeetsRule(TypeDefinition type) => false;
	}

	// NetArchTest.Rules has no full-name predicate, and HaveName matches the simple name, which a same-named type
	// elsewhere in the assembly would share. Cecil separates nested types with '/' where reflection uses '+'.
	private sealed class FullNameRule(Type fixture) : ICustomRule
	{
		private readonly string _fullName = fixture.FullName
			?? throw new ArgumentException("The type has no full name, so it can't be selected by one.", nameof(fixture));

		public bool MeetsRule(TypeDefinition type) => type.FullName.Replace('/', '+') == _fullName;
	}

	private sealed class HeaderReadingClaimsTransformation : IClaimsTransformation
	{
		public async Task<ClaimsPrincipal> TransformAsync(ClaimsPrincipal principal)
		{
			await Task.Yield();
			HttpContext context = new DefaultHttpContext();
			string role = context.Request.Headers["X-Role"].ToString();
			return new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Role, role)], "Header"));
		}
	}

	private sealed class HeaderReadingMiddleware : IMiddleware
	{
		public Task InvokeAsync(HttpContext context, RequestDelegate next)
		{
			context.Items["Role"] = context.Request.Headers["X-Role"].ToString();
			return next(context);
		}
	}

	private sealed class HeaderSignInConventionMiddleware(RequestDelegate next)
	{
		public Task InvokeAsync(HttpContext context)
		{
			string role = context.Request.Headers["X-Role"].ToString();
			context.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Role, role)], "Header"));
			return next(context);
		}
	}

	private sealed class LambdaUserAssigner
	{
		public static Func<HttpContext, string, Task> Build() => (context, role) =>
		{
			context.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Role, role)], "Header"));
			return Task.CompletedTask;
		};
	}

	private sealed class ClaimAddingTransformation : IClaimsTransformation
	{
		public Task<ClaimsPrincipal> TransformAsync(ClaimsPrincipal principal)
		{
			ClaimsPrincipal transformed = new(principal);
			transformed.AddIdentity(new ClaimsIdentity([new Claim("tenant", "one")]));
			return Task.FromResult(transformed);
		}
	}
}
