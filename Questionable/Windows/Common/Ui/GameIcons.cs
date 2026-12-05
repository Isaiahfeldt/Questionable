using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Textures.TextureWraps;

namespace Questionable.Windows.Common.Ui;

[RegisterSingleton]
internal sealed class GameIcons(
    Configuration configuration,
    ITextureProvider textureProvider,
    ILogger<GameIcons> logger) : IDisposable
{
    private bool _enabled;
    private DateTime _enabledChecked = DateTime.MinValue;
    public bool Enabled
    {
        get
        {
            if (_enabledChecked < (DateTime.Now - TimeSpan.FromSeconds(2)))
                _enabled = configuration.General.QuestIcons;
            return _enabled;
        }
    }

    public bool DrawInline(uint iconId)
    {
        if (!Enabled)
            return false;
        int size = (int)MathF.Round(ImGui.GetTextLineHeightWithSpacing());
        if (size <= 0 || Get(iconId, size) is not { } texture)
            return false;

        Vector2 position = ImGui.GetCursorScreenPos();
        ImGui.SetCursorScreenPos(new Vector2(MathF.Round(position.X), MathF.Round(position.Y)));
        ImGui.Image(texture.Handle, new Vector2(size));
        ImGui.SameLine();
        return true;
    }

    private IDalamudTextureWrap? Get(uint iconId, int size)
    {
        try
        {
            // Dalamud owns and caches this shared texture. ImGui scales it to the
            // requested display size; do not dispose the borrowed wrapper.
            return textureProvider.GetFromGameIcon(new GameIconLookup(iconId)).GetWrapOrDefault();
        }
        catch (Exception e)
        {
            logger.LogWarning(e, "Could not load icon {IconId}", iconId);
            return null;
        }
    }

    public void Dispose()
    {
        // Shared textures are owned by Dalamud.
    }
}
