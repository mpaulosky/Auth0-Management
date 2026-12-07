using Microsoft.Extensions.Configuration.UserSecrets;

namespace Tests.Shared;

public sealed class UserSecretsIsolationTests
{
	// A developer's user secrets once changed what these tests did, and could hand them real Auth0 credentials.
	[Fact]
	public void GetSecretsPathFromSecretsId_InATestRun_IsAnEmptyFolderUnderTheTests()
	{
		// Arrange

		// Act
		string path = PathHelper.GetSecretsPathFromSecretsId("any-user-secrets-id");

		// Assert
		path.Should().StartWith(AppContext.BaseDirectory);
		File.Exists(path).Should().BeFalse();
	}
}
