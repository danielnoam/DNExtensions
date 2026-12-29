using UnityEngine;

namespace DNExtensions.Systems.EffectLibrary
{
    /// <summary>
    /// Implement on the root of an effect prefab that needs to know which way it goes or how strong it is.
    /// The effect returns itself to the pool, e.g. with a PoolableAutoReturn.
    /// </summary>
    public interface IPlayableEffect
    {
        /// <summary>
        /// Called each time the effect is played, after it was placed and activated.
        /// </summary>
        /// <param name="direction">The way it goes, or zero if it has none.</param>
        /// <param name="strength">What this means is up to the effect, e.g. a size or a number of particles.</param>
        void Play(Vector3 direction, float strength);
    }
}
