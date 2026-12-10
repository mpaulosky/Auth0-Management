// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     Result.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  Domain
// =============================================

namespace Domain.Abstractions;

/// <summary>
///   The outcome of an operation that can fail in an expected way: success, or failure with a <see cref="ResultError" />.
/// </summary>
public class Result
{
	/// <summary>
	///   Initializes a new instance of the <see cref="Result" /> class.
	/// </summary>
	/// <param name="error">The failure, or <see langword="null" /> for success.</param>
	protected Result(ResultError? error)
	{
		Error = error;
	}

	/// <summary>
	///   Gets a value indicating whether the operation succeeded.
	/// </summary>
	public bool Success => Error is null;

	/// <summary>
	///   Gets a value indicating whether the operation failed.
	/// </summary>
	public bool Failure => Error is not null;

	/// <summary>
	///   Gets the failure, or <see langword="null" /> when the operation succeeded.
	/// </summary>
	public ResultError? Error { get; }

	/// <summary>
	///   Creates a successful result.
	/// </summary>
	/// <returns>A successful <see cref="Result" />.</returns>
	public static Result Ok()
	{
		return new Result(null);
	}

	/// <summary>
	///   Creates a failed result.
	/// </summary>
	/// <param name="code">The stable error code, such as <c>"User.NotFound"</c>.</param>
	/// <param name="message">The readable message.</param>
	/// <returns>A failed <see cref="Result" />.</returns>
	/// <exception cref="ArgumentException">The code or the message is blank.</exception>
	public static Result Fail(string code, string message)
	{
		return new Result(CreateError(code, message));
	}

	/// <summary>
	///   Creates a successful result that carries a value.
	/// </summary>
	/// <typeparam name="T">The value's type.</typeparam>
	/// <param name="value">The value.</param>
	/// <returns>A successful <see cref="Result{T}" />.</returns>
	public static Result<T> Ok<T>(T value)
	{
		return new Result<T>(value, null);
	}

	/// <summary>
	///   Creates a failed result for an operation that returns a value.
	/// </summary>
	/// <typeparam name="T">The value's type.</typeparam>
	/// <param name="code">The stable error code, such as <c>"User.NotFound"</c>.</param>
	/// <param name="message">The readable message.</param>
	/// <returns>A failed <see cref="Result{T}" /> with no value.</returns>
	/// <exception cref="ArgumentException">The code or the message is blank.</exception>
	public static Result<T> Fail<T>(string code, string message)
	{
		return new Result<T>(default, CreateError(code, message));
	}

	private static ResultError CreateError(string code, string message)
	{
		// A blank code can't be matched on and a blank message tells a person nothing: both are bugs in the caller.
		ArgumentException.ThrowIfNullOrWhiteSpace(code);
		ArgumentException.ThrowIfNullOrWhiteSpace(message);
		return new ResultError(code, message);
	}
}

/// <summary>
///   The outcome of an operation that returns a value: the value on success, or a <see cref="ResultError" />.
/// </summary>
/// <typeparam name="T">The value's type.</typeparam>
public sealed class Result<T> : Result
{
	internal Result(T? value, ResultError? error)
		: base(error)
	{
		Value = value;
	}

	/// <summary>
	///   Gets the value when the operation succeeded; the default for <typeparamref name="T" /> when it failed.
	/// </summary>
	public T? Value { get; }
}
