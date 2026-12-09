namespace UI.InMemory;

/// <summary>
///   A User holding a Role in an <see cref="InMemoryTenant" />.
/// </summary>
/// <param name="RoleId">The Role's identifier.</param>
/// <param name="UserId">The User's identifier.</param>
public sealed record Membership(string RoleId, string UserId);
