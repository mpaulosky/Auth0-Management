namespace UI.Preview;

// Whoever reaches the preview is signed in as an Admin, so it refuses to be told to listen anywhere but loopback.
internal static class PreviewAddress
{
	public static bool TryGetLoopbackPort(string? urls, out int port)
	{
		bool loopback = Uri.TryCreate(urls, UriKind.Absolute, out Uri? address)
			&& address.Scheme == Uri.UriSchemeHttp
			&& address.IsLoopback;
		port = loopback ? address!.Port : 0; // loopback is true only when the URL parsed.
		return loopback;
	}
}
