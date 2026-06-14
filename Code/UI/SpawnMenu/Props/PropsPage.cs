using Sandbox;
using Sandbox.UI;

[Title( "#spawnmenu.tab.props" ), Order( 0 ), Icon( "" )]
public class PropsPage : BaseSpawnMenu
{
	protected override void Rebuild()
	{
		AddHeader( "Allowed Props" );

		AddOption( "", "Furniture", () => new SpawnPageCloud() { Category = "furniture" } );
		AddOption( "", "Nature", () => new SpawnPageCloud() { Category = "nature" } );
		AddOption( "", "Food", () => new SpawnPageCloud() { Category = "food" } );
		AddOption( "", "Props", () => new SpawnPageCloud() { Category = "prop" } );
	}
}
