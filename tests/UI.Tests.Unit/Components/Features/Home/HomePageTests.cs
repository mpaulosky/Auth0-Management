using Domain.Constants;

using UI.Components.Features.Home;

namespace UI.Tests.Unit.Components.Features.Home;

public class HomePageTests : BunitContext
{
	[Fact]
	public void Render_Always_ShowsTheAppNameAsTheHeading()
	{
		// Arrange
		AddAuthorization();

		// Act
		IRenderedComponent<HomePage> page = Render<HomePage>();

		// Assert
		page.Find("h1").TextContent.Should().Be(ApplicationConstants.AppName);
	}
}
