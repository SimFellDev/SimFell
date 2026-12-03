using Fellowship.SDK;
using Fellowship.SDK.Client;

namespace FellowshipSim.Codex.Generators;

internal static class Textures
{
    public static string Url(string texture) => CodexAddresses.Texture(texture, TextureSize.Full).AbsoluteUri;
}
