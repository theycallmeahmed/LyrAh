using System.IO;
using System.Linq;
using Xunit;

namespace LyrAh.Tests;

public class CatalogueTests
{
	[Fact]
	public void Ids_and_names_are_unique()
	{
		Assert.Equal(Catalogue.All.Length, Catalogue.All.Select(e => e.Id).Distinct().Count());
		Assert.Equal(Catalogue.All.Length, Catalogue.All.Select(e => e.Name).Distinct().Count());
	}

	[Fact]
	public void Every_style_belongs_to_a_known_group_and_says_what_it_is()
	{
		Assert.All(Catalogue.All, e =>
		{
			Assert.Contains(e.Group, Catalogue.Groups);
			Assert.False(string.IsNullOrWhiteSpace(e.About));
		});
	}

	[Fact]
	public void Every_style_has_a_picture_and_no_picture_is_left_over()
	{
		string dir = new DirectoryInfo(System.AppContext.BaseDirectory).FullName;
		while (!Directory.Exists(Path.Combine(dir, "Assets", "Thumbs"))) dir = Path.GetDirectoryName(dir)!;
		while (File.Exists(Path.Combine(dir, "LyrAh.csproj")) == false) dir = Path.GetDirectoryName(dir)!;
		var pictures = Directory.GetFiles(Path.Combine(dir, "Assets", "Thumbs"), "*.jpg").Select(Path.GetFileNameWithoutExtension).OrderBy(x => x);
		Assert.Equal(Catalogue.All.Select(e => e.Id).OrderBy(x => x), pictures!);
	}

	[Theory]
	[InlineData("lockscreen", "lockscreen")]
	[InlineData("city", "manhattan")]
	[InlineData("fisheyevisual", "fisheye")]
	[InlineData("hologram", Catalogue.Default)]
	[InlineData("never-existed", Catalogue.Default)]
	[InlineData(null, Catalogue.Default)]
	public void A_saved_style_always_opens_something(string? saved, string expected)
	{
		Assert.Equal(expected, Catalogue.Resolve(saved));
	}

	[Theory]
	[InlineData("web")] [InlineData("fisheyevisual")] [InlineData("codestylevisual")] [InlineData("chrome")] [InlineData("breath")]
	[InlineData("tunnel")] [InlineData("spiral")] [InlineData("globe")] [InlineData("collage")] [InlineData("shoal")] [InlineData("orb")]
	[InlineData("veil")] [InlineData("dream")] [InlineData("fall")] [InlineData("lane")] [InlineData("sea")] [InlineData("kaleidoscope")] [InlineData("glasshand")] [InlineData("hologram")]
	public void Removed_styles_resolve_to_one_that_exists(string gone)
	{
		Assert.False(Catalogue.Has(gone));
		Assert.True(Catalogue.Has(Catalogue.Resolve(gone)));
	}
}
