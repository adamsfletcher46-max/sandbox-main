using Sandbox;
using System;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace LightRP;

public readonly record struct LightRPYouTubeVideoMetadata( string Title, int DurationSeconds );

public static class LightRPYouTubeApiClient
{
	private sealed class OEmbedResponse
	{
		[JsonPropertyName( "title" )]
		public string Title { get; set; } = "";
	}

	public static async Task<LightRPYouTubeVideoMetadata?> TryGetMetadata( string videoId )
	{
		if ( string.IsNullOrWhiteSpace( videoId ) || !IsValidYouTubeVideoId( videoId ) )
			return null;

		try
		{
			var url = $"https://www.youtube.com/oembed?url={Uri.EscapeDataString( $"https://www.youtube.com/watch?v={videoId}" )}&format=json";
			var response = await Http.RequestAsync( url, "GET" );

			if ( !response.IsSuccessStatusCode )
				return null;

			var json = await response.Content.ReadAsStringAsync();
			var data = System.Text.Json.JsonSerializer.Deserialize<OEmbedResponse>( json );

			var title = (data?.Title ?? "YouTube Video").Trim();

			if ( title.Length > 120 )
				title = title[..120];

			var duration = await TryGetDurationSeconds( videoId );

			return new LightRPYouTubeVideoMetadata( title, duration );
		}
		catch ( Exception e )
		{
			Log.Warning( $"[LightRP TV] Failed to get YouTube metadata: {e.Message}" );
			return null;
		}
	}

	private static async Task<int> TryGetDurationSeconds( string videoId )
	{
		try
		{
			var watchUrl = $"https://www.youtube.com/watch?v={Uri.EscapeDataString( videoId )}";
			var response = await Http.RequestAsync( watchUrl, "GET" );

			if ( !response.IsSuccessStatusCode )
				return 0;

			var html = await response.Content.ReadAsStringAsync();

			if ( string.IsNullOrWhiteSpace( html ) )
				return 0;

			var match = Regex.Match( html, @"""lengthSeconds""\s*:\s*""(\d+)""" );

			if ( match.Success && int.TryParse( match.Groups[1].Value, out var seconds ) )
				return seconds;
		}
		catch
		{
		}

		return 0;
	}

	public static bool IsValidYouTubeVideoId( string videoId )
	{
		if ( string.IsNullOrWhiteSpace( videoId ) )
			return false;

		if ( videoId.Length != 11 )
			return false;

		foreach ( var c in videoId )
		{
			if ( !char.IsLetterOrDigit( c ) && c != '-' && c != '_' )
				return false;
		}

		return true;
	}

	public static bool IsValidYouTubePlaylistId( string playlistId )
	{
		if ( string.IsNullOrWhiteSpace( playlistId ) )
			return false;

		if ( playlistId.Length is < 10 or > 128 )
			return false;

		foreach ( var c in playlistId )
		{
			if ( !char.IsLetterOrDigit( c ) && c != '-' && c != '_' )
				return false;
		}

		return true;
	}
}
