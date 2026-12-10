// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     ResultError.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  Domain
// =============================================

namespace Domain.Abstractions;

/// <summary>
///   Why an operation failed: a stable code that tests and callers match on, such as <c>"User.NotFound"</c>, and a
///   message a person can read.
/// </summary>
/// <param name="Code">The stable error code, in the form <c>"Concept.Reason"</c>.</param>
/// <param name="Message">The readable message.</param>
public sealed record ResultError(string Code, string Message);
