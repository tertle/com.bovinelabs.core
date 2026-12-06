namespace BovineLabs.Core.Authoring.Settings
{
    using System;

    /// <summary>The EditorSettings routes assigned to the settings prefab being baked.</summary>
    public readonly struct SettingsWorlds(string[] routes)
    {
        public bool Contains(string world)
        {
            foreach (var route in routes)
            {
                if (string.Equals(route, world, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
