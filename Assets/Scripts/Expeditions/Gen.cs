using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Generated placeholder art and sounds from Assets/Generated (Resources/GenSprites, Resources/GenSounds).
/// Everything loaded through here is meant to be redrawn by hand later.
/// </summary>
public static class Gen {
    private static readonly Dictionary<string, Sprite> Sprites = new();
    private static readonly Dictionary<string, AudioClip> Clips = new();

    public static Sprite Sprite(string name) {
        if (!Sprites.TryGetValue(name, out Sprite sprite)) {
            sprite = Resources.Load<Sprite>("GenSprites/" + name);
            if (sprite == null) {
                Debug.LogWarning("Gen: no sprite " + name);
            }

            Sprites[name] = sprite;
        }

        return sprite;
    }

    public static void Sfx(string name, float volume = 1f) {
        if (!Clips.TryGetValue(name, out AudioClip clip)) {
            clip = Resources.Load<AudioClip>("GenSounds/" + name);
            Clips[name] = clip;
        }

        if (Audio.Instance != null) {
            Audio.Instance.PlayClip(clip, volume);
        }
    }
}
