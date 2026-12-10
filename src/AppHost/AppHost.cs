// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     AppHost.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  AppHost
// =============================================

using Aspire.Hosting.Dotnet;

using Domain.Constants;

IDistributedApplicationBuilder builder = DistributedApplication.CreateBuilder(args);

// The AppHost shares UI's UserSecretsId, so these read the same Auth0:* user secrets as `dotnet run --project src/UI`.
// When one is missing, the Aspire dashboard asks for it.
IResourceBuilder<ParameterResource> auth0Domain = builder.AddParameterFromConfiguration("auth0-domain", "Auth0:Domain");
IResourceBuilder<ParameterResource> auth0ClientId =
	builder.AddParameterFromConfiguration("auth0-client-id", "Auth0:ClientId");
IResourceBuilder<ParameterResource> auth0ClientSecret =
	builder.AddParameterFromConfiguration("auth0-client-secret", "Auth0:ClientSecret", secret: true);

// The Machine to Machine application that calls the Management API: separate from the sign-in application above.
IResourceBuilder<ParameterResource> auth0ManagementDomain =
	builder.AddParameterFromConfiguration("auth0-management-domain", "Auth0:Management:Domain");
IResourceBuilder<ParameterResource> auth0ManagementClientId =
	builder.AddParameterFromConfiguration("auth0-management-client-id", "Auth0:Management:ClientId");
IResourceBuilder<ParameterResource> auth0ManagementClientSecret =
	builder.AddParameterFromConfiguration("auth0-management-client-secret", "Auth0:Management:ClientSecret",
		secret: true);

// With no launch profile named, Aspire starts the UI with its launch profile of the same name as the AppHost's: https
// locally, http where there's no developer certificate, which the tests pick with DOTNET_LAUNCH_PROFILE. The health
// check holds WebApp back from "healthy" until it answers /health, mapped in Development. The path is relative to this
// project's folder: keep it in step with AppHost.csproj's ProjectReference to UI.
IResourceBuilder<DotnetProjectResource> webApp = builder.AddDotnetProject(ApplicationConstants.Website, "../UI/UI.csproj")
	.WithHttpHealthCheck("/health")
	.WithEnvironment("Auth0__Domain", auth0Domain)
	.WithEnvironment("Auth0__ClientId", auth0ClientId)
	.WithEnvironment("Auth0__ClientSecret", auth0ClientSecret)
	.WithEnvironment("Auth0__Management__Domain", auth0ManagementDomain)
	.WithEnvironment("Auth0__Management__ClientId", auth0ManagementClientId)
	.WithEnvironment("Auth0__Management__ClientSecret", auth0ManagementClientSecret);

// The role claim type is optional and WebApp has its own default, so it's passed on only when it's set.
string? auth0RoleClaimType = builder.Configuration["Auth0:RoleClaimType"];
if (!string.IsNullOrEmpty(auth0RoleClaimType))
{
	webApp.WithEnvironment("Auth0__RoleClaimType", auth0RoleClaimType);
}

// The Management API audience is optional too: WebApp defaults it to https://{Domain}/api/v2/.
string? auth0ManagementAudience = builder.Configuration["Auth0:Management:Audience"];
if (!string.IsNullOrEmpty(auth0ManagementAudience))
{
	webApp.WithEnvironment("Auth0__Management__Audience", auth0ManagementAudience);
}

builder.Build().Run();
