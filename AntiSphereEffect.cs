using System;
using System.Collections;
using UnityEngine;
using BepInEx.Logging;
using Photon.Pun;

namespace Peak.AP
{
    public static class AntiSphereEffect
    {
        public const float DEFAULT_LIFETIME = 60f;
        public const float SHRINK_DURATION = 2f;
        public const float EXPANDING_START_SCALE = 0.25f;
        public const float EXPANDING_END_SCALE = 3f;

        public static void SpawnAntiSphereOnPlayer(ManualLogSource log, PhotonView view, float lifetime = DEFAULT_LIFETIME)
        {
            SpawnOnPlayer(log, view, lifetime, false);
        }

        public static void SpawnExpandingAntiSphereOnPlayer(ManualLogSource log, PhotonView view, float lifetime = DEFAULT_LIFETIME)
        {
            SpawnOnPlayer(log, view, lifetime, true);
        }

        private static void SpawnOnPlayer(ManualLogSource log, PhotonView view, float lifetime, bool expanding)
        {
            string label = expanding ? "expanding anti-sphere" : "anti-sphere";
            try
            {
                var targetCharacter = TrapHelpers.GetRandomValidCharacter();
                if (targetCharacter == null)
                {
                    log.LogWarning($"[PeakPelago] Cannot spawn {label} - no valid characters found");
                    return;
                }

                string characterName = targetCharacter == Character.localCharacter
                    ? "local player"
                    : targetCharacter.characterName;

                Vector3 spawnPosition = targetCharacter.Center;
                log.LogInfo($"[PeakPelago] Spawning {label} at {characterName}'s position: {spawnPosition}");

                if (view != null && PhotonNetwork.IsConnected)
                {
                    string rpc = expanding ? "RPC_SpawnExpandingAntiSphere" : "RPC_SpawnAntiSphere";
                    view.RPC(rpc, RpcTarget.All, spawnPosition.x, spawnPosition.y, spawnPosition.z, lifetime);
                }
                else if (expanding)
                {
                    SpawnExpandingAntiSphereAt(log, spawnPosition, lifetime);
                }
                else
                {
                    SpawnAntiSphereAt(log, spawnPosition, lifetime);
                }
            }
            catch (Exception ex)
            {
                log.LogError($"[PeakPelago] Error spawning {label}: {ex.Message}");
                log.LogError($"[PeakPelago] Stack trace: {ex.StackTrace}");
            }
        }

        public static void SpawnAntiSphereAt(ManualLogSource log, Vector3 position, float lifetime)
        {
            SpawnAt(log, position, lifetime, 1f, 1f, 0f);
        }

        public static void SpawnExpandingAntiSphereAt(ManualLogSource log, Vector3 position, float lifetime)
        {
            SpawnAt(log, position, lifetime, EXPANDING_START_SCALE, EXPANDING_END_SCALE, lifetime);
        }

        private static void SpawnAt(ManualLogSource log, Vector3 position, float lifetime, float startScale, float endScale, float growDuration)
        {
            try
            {
                GameObject template = ResolveTemplate();
                if (template == null)
                {
                    log.LogWarning("[PeakPelago] Anti-Sphere - could not find an AntiSphere to clone");
                    return;
                }

                GameObject sphere = UnityEngine.Object.Instantiate(template, position, Quaternion.identity);
                sphere.name = "AntiSphere_PeakPelago";
                sphere.SetActive(true);

                var antiSphere = sphere.GetComponent<global::Peak.AntiSphere>();
                if (antiSphere == null)
                {
                    log.LogWarning("[PeakPelago] Anti-Sphere - clone has no AntiSphere component, falling back to timed destroy");
                    if (lifetime > 0f)
                    {
                        UnityEngine.Object.Destroy(sphere, lifetime);
                    }
                    return;
                }

                if (lifetime > 0f)
                {
                    antiSphere.hasLifetime = false;
                }

                var controller = sphere.AddComponent<AntiSphereLifetime>();
                controller.Begin(antiSphere, lifetime, startScale, endScale, growDuration);
            }
            catch (Exception ex)
            {
                log.LogError($"[PeakPelago] Error creating anti-sphere: {ex.Message}");
            }
        }

        private static GameObject ResolveTemplate()
        {
            GameObject prefab = Resources.Load<GameObject>("AntiSphere");
            if (prefab != null) return prefab;

            var existing = UnityEngine.Object.FindAnyObjectByType<global::Peak.AntiSphere>(FindObjectsInactive.Include);
            if (existing != null) return existing.gameObject;

            var all = Resources.FindObjectsOfTypeAll<global::Peak.AntiSphere>();
            if (all.Length > 0) return all[0].gameObject;

            return null;
        }
    }

    public class AntiSphereLifetime : MonoBehaviour
    {
        private global::Peak.AntiSphere _sphere;
        private Vector3 _baseScale;
        private bool _released;

        public void Begin(global::Peak.AntiSphere sphere, float lifetime, float startScale, float endScale, float growDuration)
        {
            _sphere = sphere;
            _baseScale = transform.localScale;
            transform.localScale = _baseScale * startScale;

            if (lifetime > 0f)
            {
                StartCoroutine(LifetimeRoutine(lifetime, startScale, endScale, growDuration));
            }
            else
            {
                transform.localScale = _baseScale * endScale;
            }
        }

        private IEnumerator LifetimeRoutine(float lifetime, float startScale, float endScale, float growDuration)
        {
            float elapsed = 0f;
            while (elapsed < growDuration)
            {
                elapsed += Time.deltaTime;
                float progress = Mathf.Clamp01(elapsed / growDuration);
                transform.localScale = _baseScale * Mathf.Lerp(startScale, endScale, progress);
                yield return null;
            }
            transform.localScale = _baseScale * endScale;

            float remaining = lifetime - elapsed;
            if (remaining > 0f)
            {
                yield return new WaitForSeconds(remaining);
            }

            Vector3 shrinkStart = transform.localScale;
            float shrinkElapsed = 0f;
            while (shrinkElapsed < AntiSphereEffect.SHRINK_DURATION)
            {
                shrinkElapsed += Time.deltaTime;
                float progress = Mathf.Clamp01(shrinkElapsed / AntiSphereEffect.SHRINK_DURATION);
                transform.localScale = shrinkStart * (1f - progress * progress * progress);
                yield return null;
            }

            ReleaseCharacters();
            Destroy(gameObject);
        }

        private void OnDestroy()
        {
            ReleaseCharacters();
        }

        private void ReleaseCharacters()
        {
            if (_released) return;
            _released = true;

            try
            {
                if (ReferenceEquals(_sphere, null)) return;
                var active = _sphere.ACTIVE_CHARACTERS;
                if (active == null || active.Count == 0) return;

                Character local = Character.localCharacter;
                bool localWasInside = false;
                for (int i = active.Count - 1; i >= 0; i--)
                {
                    Character character = active[i];
                    active.RemoveAt(i);
                    if (local != null && character == local)
                    {
                        localWasInside = true;
                    }
                }

                if (localWasInside && GUIManager.instance != null)
                {
                    GUIManager.instance.EndAnti();
                }
            }
            catch (Exception)
            {
            }
        }
    }
}
