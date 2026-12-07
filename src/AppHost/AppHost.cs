using Aspire.Hosting;

using Domain.Constants;

IDistributedApplicationBuilder builder = DistributedApplication.CreateBuilder(args);

// With no launch profile named, Aspire starts the UI with its launch profile of the same name as the AppHost's: https
// locally, http where there's no developer certificate, which the tests pick with DOTNET_LAUNCH_PROFILE. The health
// check holds WebApp back from "healthy" until it answers /health, mapped in Development. The path is relative to this
// project's folder: keep it in step with AppHost.csproj's ProjectReference to UI.
builder.AddDotnetProject(ApplicationConstants.Website, "../UI/UI.csproj")
	.WithHttpHealthCheck("/health");

builder.Build().Run();
