using Microsoft.AspNetCore.Components;

namespace TwStock.UI.Pages;

/// <summary>Component catalog (Storybook equivalent, D-8). Routable only in Debug builds (REQ-CMP-5).</summary>
#if DEBUG
[Route("/catalog")]
#endif
public partial class Catalog
{
}
