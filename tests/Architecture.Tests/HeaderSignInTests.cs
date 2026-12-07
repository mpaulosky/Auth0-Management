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
	[InlineData(typeof(HeaderSignInEndpoint))]
	[InlineData(typeof(HeaderSignInService))]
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
		private const string HttpNamespace = "Microsoft.AspNetCore.Http";

		public bool MeetsRule(TypeDefinition type)
		{
			List<TypeDefinition> declared = [.. SelfAndNested(type)];
			if (declared.Exists(SetsUser))
			{
				return true;
			}

			return RunsBeforeAuthorization(type) && declared.Exists(ReadsHeaders);
		}

		private static IEnumerable<TypeDefinition> SelfAndNested(TypeDefinition type)
		{
			yield return type;
			foreach (TypeDefinition nested in type.NestedTypes)
			{
				foreach (TypeDefinition descendant in SelfAndNested(nested))
				{
					yield return descendant;
				}
			}
		}

		private static IEnumerable<Instruction> Instructions(TypeDefinition type) =>
			type.Methods.Where(method => method.HasBody).SelectMany(method => method.Body.Instructions);

		private static bool SetsUser(TypeDefinition type) =>
			Instructions(type).Any(instruction => instruction.Operand is MethodReference
			{
				Name: "set_User",
				DeclaringType: { Namespace: HttpNamespace, Name: "HttpContext" or "DefaultHttpContext" },
			});

		// A claims transformation or middleware runs on every request before authorization, so a header it reads could
		// decide who the caller is. Hoisted locals of an async method become fields, so field types count as well.
		private static bool ReadsHeaders(TypeDefinition type) =>
			type.Fields.Any(field => IsHeaderDictionary(field.FieldType))
			|| type.Methods.Where(method => method.HasBody)
				.SelectMany(method => method.Body.Variables)
				.Any(variable => IsHeaderDictionary(variable.VariableType))
			|| Instructions(type).Any(instruction => instruction.Operand is MethodReference method && ReadsHeaders(method));

		private static bool ReadsHeaders(MethodReference method) =>
			method is { Name: "get_Headers", DeclaringType: { Namespace: HttpNamespace, Name: "HttpRequest" } }
			|| IsHeaderDictionary(method.DeclaringType)
			|| IsHeaderDictionary(method.ReturnType)
			|| method.Parameters.Any(parameter => IsHeaderDictionary(parameter.ParameterType));

		private static bool IsHeaderDictionary(TypeReference type) =>
			type is { Namespace: HttpNamespace, Name: "IHeaderDictionary" };

		// NetArchTest's interface checks compare Cecil definitions and may miss an interface a base type implements, so
		// the rule resolves the type with reflection, as AuthenticationHandlerTests does.
		private static bool RunsBeforeAuthorization(TypeDefinition type)
		{
			string name = $"{ToReflectionName(type.FullName)}, {type.Module.Assembly.FullName}";
			Type resolved = Type.GetType(name)
				?? throw new InvalidOperationException($"The type {name} couldn't be resolved, so the rule can't check it.");
			return typeof(IClaimsTransformation).IsAssignableFrom(resolved)
				|| typeof(IMiddleware).IsAssignableFrom(resolved)
				|| IsConventionMiddleware(resolved);
		}

		private static bool IsConventionMiddleware(Type type) =>
			type.GetMethods(BindingFlags.Public | BindingFlags.Instance).Any(method =>
				method.Name is "Invoke" or "InvokeAsync"
				&& method.GetParameters() is [{ ParameterType: Type first }, ..]
				&& first == typeof(HttpContext));

		// Cecil writes a type's full name unescaped and separates nested types with '/', but Type.GetType reads an
		// assembly-qualified name, where ',', '[', ']', '&', '*', '+' and '\' are special.
		private static string ToReflectionName(string cecilFullName) =>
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

	private sealed class HeaderSignInEndpoint
	{
		public static async Task SignInFromHeaderAsync(HttpContext context)
		{
			string role = context.Request.Headers["X-Role"].ToString();
			await context.SignInAsync(new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Role, role)], "Header")));
		}
	}

	private sealed class HeaderSignInService(IAuthenticationService authentication)
	{
		public Task SignInFromHeaderAsync(HttpContext context)
		{
			string role = context.Request.Headers["X-Role"].ToString();
			ClaimsPrincipal principal = new(new ClaimsIdentity([new Claim(ClaimTypes.Role, role)], "Header"));
			return authentication.SignInAsync(context, "Cookies", principal, properties: null);
		}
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
