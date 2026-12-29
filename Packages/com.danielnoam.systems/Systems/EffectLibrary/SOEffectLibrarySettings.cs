using System;
using DNExtensions.Utilities;
using UnityEngine;

namespace DNExtensions.Systems.EffectLibrary
{
    /// <summary>
    /// A mapping between a string ID and an effect prefab.
    /// </summary>
    [Serializable]
    public struct EffectMapping
    {
        public string id;
        public GameObject prefab;
    }

    /// <summary>
    /// The list of effects the EffectLibrary can play. Must be placed in a Resources folder for runtime access.
    /// </summary>
    [UniqueSO]
    public class SOEffectLibrarySettings : ScriptableObject
    {
        private static SOEffectLibrarySettings _instance;

        public static SOEffectLibrarySettings Instance
        {
            get
            {
                if (_instance) return _instance;
                _instance = Resources.Load<SOEffectLibrarySettings>("EffectLibrarySettings");

#if UNITY_EDITOR
                if (!_instance)
                {
                    Debug.LogWarning("EffectLibrarySettings not found in Resources folder. Create one via DNExtensions > Effect Library Settings");
                }
#endif
                return _instance;
            }
        }

        [SerializeField] private EffectMapping[] effects = Array.Empty<EffectMapping>();

        public EffectMapping[] Effects => effects;
    }
}
