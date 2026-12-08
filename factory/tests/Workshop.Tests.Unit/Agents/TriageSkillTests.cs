namespace Workshop.Tests.Unit.Agents;

// Triage reads untrusted issue text and decides what the Workshop may build and merge, so only a person may start it.
public sealed class TriageSkillTests
{
	private static readonly string SkillPath =
		Path.Combine(RepositoryRoot.Find(), ".claude", "skills", "triage", "SKILL.md");

	[Fact]
	public void Frontmatter_TriageSkill_RunsOnlyWhenAPersonTypesIt()
	{
		// Arrange

		// Act
		Dictionary<string, string> frontmatter = Frontmatter.Read(SkillPath);

		// Assert
		frontmatter.Should().Contain("name", "triage").And.Contain("disable-model-invocation", "true");
		frontmatter.Should().ContainKey("description").And.ContainKey("argument-hint");
	}

	// The queue honors only the relationship, so "needs #12" in an issue's text blocks nothing.
	[Fact]
	public void Body_TriageSkill_RecordsABlockerAsGitHubsRelationship()
	{
		// Arrange

		// Act
		string skill = File.ReadAllText(SkillPath);

		// Assert
		skill.Should().Contain("dependencies/blocked_by").And.Contain("protectedPaths").And.Contain("manual-run");
	}
}
