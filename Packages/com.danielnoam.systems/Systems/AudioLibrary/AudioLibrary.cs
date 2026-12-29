using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

namespace DNExtensions.Systems.AudioLibrary
{
    /// <summary>
    /// A centralized audio manager that handles playing audio clips and profiles based on string IDs.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("")]
    public class AudioLibrary : MonoBehaviour
    {
        public static AudioLibrary Instance { get; private set;}

        private SOAudioLibrarySettings _librarySettings;
        private int _preWarmAmount = 20;
        private int _maxPoolSize = 1000;

        private readonly Dictionary<string, AudioData> _audioCache = new();
        private readonly Dictionary<string, AudioSource> _activeLoopSources = new();
        private readonly Queue<AudioSource> _pool = new();
        private readonly Dictionary<AudioSource, OneShot> _activeOneShots = new();
        private readonly Dictionary<AudioSource, Transform> _followedTargets = new();
        private readonly List<AudioSource> _sourcesToStop = new();
        private int _totalCreatedSources;

        private struct OneShot
        {
            public string ID;
            public Coroutine ReturnRoutine;
        }

        private struct AudioData
        {
            public Object AudioObject;
            public AudioMixerGroup Group;
        }

        private void Awake()
        {
            if (Instance)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        private void LateUpdate()
        {
            foreach (var (source, target) in _followedTargets)
            {
                if (target) source.transform.position = target.position;
            }
        }


        #region Audio Handling Logic

        /// <summary>
        /// Initializes the audio library with the provided settings and pre-warms the audio source pool.
        /// </summary>
        /// <param name="settings">Audio library settings containing categories and mappings.</param>
        public void Initialize(SOAudioLibrarySettings settings)
        {
            _librarySettings = settings;
            if (settings.LimitPoolSize)
            {
                _maxPoolSize = settings.LimitPoolSize.Value;
            }
            if (settings.PreWarm)
            {
                _preWarmAmount = settings.PreWarm.Value;
                CreatePool();
            }
            InitializeCache();
            
        }

        private void InitializeCache()
        {
            if (!_librarySettings) return;
            foreach (var category in _librarySettings.AudioCategories)
            {
                if (!category) continue;
                foreach (var mapping in category.AudioMappings)
                {
                    if (string.IsNullOrEmpty(mapping.id) || !mapping.audioObject) continue;

                    _audioCache[mapping.id] = new AudioData
                    {
                        AudioObject = mapping.audioObject,
                        Group = category.AudioMixerGroup
                    };
                }
            }
        }

        private bool TryGetAudioData(string audioID, out AudioData data)
        {
            data = default;
            
            if (string.IsNullOrEmpty(audioID))
            {
                return false;
            }
            
            if (_audioCache.TryGetValue(audioID, out data))
            {
                return true;
            }
            
            Debug.LogWarning($"AudioManager: ID '{audioID}' not found.");
            return false;
        }


        private bool ConfigureSource(AudioSource source, AudioData data, Vector3 pos, bool usePos)
        {
            source.outputAudioMixerGroup = data.Group;
            source.transform.position = usePos ? pos : transform.position;

            if (data.AudioObject is SOAudioProfile profile)
            {
                var settings = profile.GetSettings();
                source.clip = settings.clip;
                source.volume = settings.volume;
                source.pitch = settings.pitch;
                source.panStereo = settings.stereoPan;
                source.spatialBlend = settings.spatialBlend;
                source.reverbZoneMix = settings.reverbZoneMix;
                source.bypassEffects = settings.bypassEffects;
                source.bypassListenerEffects = settings.bypassListenerEffects;
                source.bypassReverbZones = settings.bypassReverbZones;
                source.loop = settings.loop;

                if (settings.set3DSettings)
                {
                    source.dopplerLevel = settings.dopplerLevel;
                    source.spread = settings.spread;
                    source.minDistance = settings.minDistance;
                    source.maxDistance = settings.maxDistance;
                    source.rolloffMode = settings.rolloffMode;
                }
            }
            else if (data.AudioObject is AudioClip clip)
            {
                source.clip = clip;
                source.volume = 1f;
                source.pitch = 1f;
                source.panStereo = 0f;
                source.spatialBlend = usePos ? 1f : 0f;
                source.loop = false;
            }

            return source.clip;
        }

        private void SetupAndPlay(string id, AudioSource source, AudioData data, Vector3 pos, bool usePos, float pitchMultiplier = 1f, float volumeMultiplier = 1f, Transform followTarget = null)
        {
            if (!source) return;
            
            source.gameObject.SetActive(true);

            if (!ConfigureSource(source, data, pos, usePos))
            {
                ReturnSourceToPool(source);
                return;
            }

            source.pitch *= pitchMultiplier;
            source.volume *= volumeMultiplier;
            if (followTarget) _followedTargets[source] = followTarget;

            if (source.loop)
            {
                // Playing the same loop ID again replaces the old source, which would otherwise never be returned
                if (_activeLoopSources.TryGetValue(id, out var previous) && previous != source)
                {
                    ReturnSourceToPool(previous);
                }
                _activeLoopSources[id] = source;
            }

            source.Play();

            if (!source.loop)
            {
                _activeOneShots[source] = new OneShot
                {
                    ID = id,
                    ReturnRoutine = StartCoroutine(AutoReturnRoutine(source, source.clip.length / Mathf.Max(0.01f, Mathf.Abs(source.pitch)), id))
                };
            }
        }

        private void StopOneShots(string id, float fadeOutTime)
        {
            _sourcesToStop.Clear();
            foreach (var (source, oneShot) in _activeOneShots)
            {
                if (oneShot.ID == id) _sourcesToStop.Add(source);
            }

            foreach (AudioSource source in _sourcesToStop)
            {
                // The source goes back now, so the return that was planned for the end of the clip must not happen
                StopCoroutine(_activeOneShots[source].ReturnRoutine);
                _activeOneShots.Remove(source);

                if (fadeOutTime > 0f) StartCoroutine(FadeOut(source, fadeOutTime));
                else ReturnSourceToPool(source);
            }
        }

        #endregion


        #region Pooling Logic

        private void CreatePool()
        {
            for (int i = 0; i < _preWarmAmount; i++)
            {
                _pool.Enqueue(CreateAudioSource());
            }
        }

        private AudioSource CreateAudioSource()
        {
            GameObject go = new GameObject($"PooledSource_{_totalCreatedSources++}");
            go.transform.SetParent(transform);
            AudioSource source = go.AddComponent<AudioSource>();
            go.SetActive(false);
            return source;
        }

        private AudioSource GetSourceFromPool()
        {
            if (_pool.Count < 1 && _totalCreatedSources >= _maxPoolSize) return null;
            return _pool.Count > 0 ? _pool.Dequeue() : CreateAudioSource();
        }

        private void ReturnSourceToPool(AudioSource source)
        {
            _activeOneShots.Remove(source);
            _followedTargets.Remove(source);
            source.Stop();
            source.gameObject.SetActive(false);
            _pool.Enqueue(source);
        }

        // Real time throughout: audio keeps playing while the game is paused, so a scaled wait would hold the source forever
        private IEnumerator AutoReturnRoutine(AudioSource source, float duration, string id = null)
        {
            yield return new WaitForSecondsRealtime(duration);

            if (!string.IsNullOrEmpty(id))
            {
                if (_activeLoopSources.TryGetValue(id, out var current) && current == source)
                {
                    _activeLoopSources.Remove(id);
                }
            }

            ReturnSourceToPool(source);
        }
        
        private IEnumerator FadeOut(AudioSource source, float duration)
        {
            float startVolume = source.volume;
            float time = 0f;

            while (time < duration)
            {
                time += Time.unscaledDeltaTime;
                source.volume = Mathf.Lerp(startVolume, 0f, time / duration);
                yield return null;
            }

            ReturnSourceToPool(source);
        }


        #endregion


        #region Public API

        /// <summary>
        /// Plays an audio clip or profile based on the provided ID.
        /// The sound will be played at the AudioManager's position and will not be spatialized.
        /// </summary>
        /// <param name="audioID"></param>
        /// <param name="pitchMultiplier">Scales the profile's pitch for this play only, e.g. to raise it per combo step.</param>
        /// <param name="volumeMultiplier">Scales the profile's volume for this play only, e.g. by how hard a hit was.</param>
        public static void Play(string audioID, float pitchMultiplier = 1f, float volumeMultiplier = 1f)
        {
            if (!Instance || !Instance.TryGetAudioData(audioID, out var data)) return;

            AudioSource source = Instance.GetSourceFromPool();
            Instance.SetupAndPlay(audioID, source, data, Vector3.zero, false, pitchMultiplier, volumeMultiplier);
        }


        /// <summary>
        /// Plays an audio clip or profile based on the provided ID at a specific world position.
        /// The sound will be spatialized based on the AudioSource settings.
        /// </summary>
        /// <param name="audioID"></param>
        /// <param name="position"></param>
        /// <param name="pitchMultiplier">Scales the profile's pitch for this play only.</param>
        /// <param name="volumeMultiplier">Scales the profile's volume for this play only, e.g. by how hard a hit was.</param>
        public static void PlayAtPosition(string audioID, Vector3 position, float pitchMultiplier = 1f, float volumeMultiplier = 1f)
        {
            if (!Instance || !Instance.TryGetAudioData(audioID, out var data)) return;

            AudioSource source = Instance.GetSourceFromPool();
            Instance.SetupAndPlay(audioID, source, data, position, true, pitchMultiplier, volumeMultiplier);
        }


        /// <summary>
        /// Plays an audio clip or profile based on the provided ID at the position of a target Transform.
        /// The sound will be spatialized based on the AudioSource settings.
        /// </summary>
        /// <param name="audioID"></param>
        /// <param name="target"></param>
        /// <param name="pitchMultiplier">Scales the profile's pitch for this play only.</param>
        /// <param name="volumeMultiplier">Scales the profile's volume for this play only, e.g. by how hard a hit was.</param>
        public static void PlayAtPosition(string audioID, Transform target, float pitchMultiplier = 1f, float volumeMultiplier = 1f)
        {
            if (!Instance || !Instance.TryGetAudioData(audioID, out var data)) return;

            AudioSource source = Instance.GetSourceFromPool();
            Instance.SetupAndPlay(audioID, source, data, target.position, true, pitchMultiplier, volumeMultiplier);
        }

        /// <summary>
        /// Plays an audio clip or profile based on the provided ID, and keeps it at the target Transform while it plays.
        /// If the target is destroyed, the sound plays on where it was last.
        /// </summary>
        /// <param name="audioID"></param>
        /// <param name="target"></param>
        /// <param name="pitchMultiplier">Scales the profile's pitch for this play only.</param>
        /// <param name="volumeMultiplier">Scales the profile's volume for this play only, e.g. by how hard a hit was.</param>
        public static void PlayFollowing(string audioID, Transform target, float pitchMultiplier = 1f, float volumeMultiplier = 1f)
        {
            if (!Instance || !Instance.TryGetAudioData(audioID, out var data)) return;

            AudioSource source = Instance.GetSourceFromPool();
            Instance.SetupAndPlay(audioID, source, data, target.position, true, pitchMultiplier, volumeMultiplier, target);
        }

        /// <summary>
        /// Plays an audio clip or profile based on the provided ID using a specific AudioSource.
        /// </summary>
        /// <param name="audioID"></param>
        /// <param name="source"></param>
        public static void PlayOnSource(string audioID, AudioSource source)
        {
            if (!Instance || !Instance.TryGetAudioData(audioID, out var data)) return;

            if (!source) return;
            if (!Instance.ConfigureSource(source, data, source.transform.position, true)) return;
            source.Play();
        }

        /// <summary>
        /// Stops a looping sound associated with the given ID.
        /// If the ID is currently playing a looping sound, it will be stopped and the AudioSource will be returned to the pool.
        /// </summary>
        /// <param name="id"></param> The ID of the looping sound to stop.
        /// <param name="fadeOutTime"> If greater than 0, the sound will fade out over the specified time.</param>
        public static void StopLoop(string id, float fadeOutTime = 0f)
        {
            if (!Instance) return;

            if (Instance._activeLoopSources.Remove(id, out AudioSource source))
            {
                if (fadeOutTime > 0f)
                {
                    Instance.StartCoroutine(Instance.FadeOut(source, fadeOutTime));
                }
                else
                {
                    Instance.ReturnSourceToPool(source);
                }
            }
        }

        /// <summary>
        /// Stops every sound that is playing with the given ID, looping or not.
        /// Sounds played on your own AudioSource are not affected.
        /// </summary>
        /// <param name="id"></param>
        /// <param name="fadeOutTime"> If greater than 0, the sounds will fade out over the specified time.</param>
        public static void Stop(string id, float fadeOutTime = 0f)
        {
            if (!Instance) return;

            StopLoop(id, fadeOutTime);
            Instance.StopOneShots(id, fadeOutTime);
        }

        /// <summary>
        /// Stops all currently playing looping sounds.
        /// All looping AudioSources will be stopped and returned to the pool.
        /// </summary>
        public static void StopAllLoops()
        {
            if (!Instance) return;

            foreach (var source in Instance._activeLoopSources.Values)
            {
                Instance.ReturnSourceToPool(source);
            }
            Instance._activeLoopSources.Clear();
        }

        #endregion


    }
}