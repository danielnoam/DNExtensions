using DNExtensions.Systems.ObjectPooling;
using UnityEngine;

namespace DNExtensions.Systems.EffectLibrary
{
    /// <summary>
    /// Plays effect prefabs in the world by their string ID, the way the AudioLibrary plays sounds.
    /// The objects come from the ObjectPooler, so give each prefab a pool in the Object Pooling Settings.
    /// </summary>
    public static class EffectLibrary
    {
        /// <summary>
        /// Plays the effect with this ID at a world position.
        /// Prefabs can use PoolableParticleSystem, PoolableVisualEffect or their own IPlayableEffect.
        /// </summary>
        /// <param name="effectID"></param>
        /// <param name="position"></param>
        /// <param name="direction">Handed to an IPlayableEffect. Anything else is turned this way.</param>
        /// <param name="strength">Handed to an IPlayableEffect.</param>
        /// <returns>The object that plays it, or null if the ID is unknown or its pool is empty.</returns>
        public static GameObject Play(string effectID, Vector3 position, Vector3 direction = default, float strength = 1f)
        {
            if (!TryGetPrefab(effectID, out GameObject prefab)) return null;

            GameObject effect = ObjectPooler.GetObjectFromPool(prefab, position, Quaternion.identity);
            if (!effect) return null;

            if (effect.TryGetComponent(out IPlayableEffect playable))
            {
                playable.Play(direction, strength);
                return effect;
            }

            if (direction != Vector3.zero) effect.transform.rotation = Quaternion.LookRotation(direction);
            if (effect.TryGetComponent(out PoolableParticleSystem particles)) particles.Play();
            else if (effect.TryGetComponent(out PoolableVisualEffect visualEffect)) visualEffect.Play();
            return effect;
        }

        /// <summary>
        /// Finds the prefab of an effect, e.g. to read its settings before playing it.
        /// </summary>
        public static bool TryGetPrefab(string effectID, out GameObject prefab)
        {
            prefab = null;
            SOEffectLibrarySettings settings = SOEffectLibrarySettings.Instance;
            if (!settings) return false;

            foreach (EffectMapping effect in settings.Effects)
            {
                if (effect.id != effectID || !effect.prefab) continue;

                prefab = effect.prefab;
                return true;
            }

            Debug.LogWarning($"[EffectLibrary] ID '{effectID}' not found.");
            return false;
        }
    }
}
