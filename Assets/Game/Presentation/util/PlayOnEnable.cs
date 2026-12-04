using System.Collections;
using UnityEngine;

public enum OnEndMode {
    Nothing,
    Disable,
    Destroy
}

public class PlayOnEnable : MonoBehaviour {
    [SerializeField] private OnEndMode onEnd;
    [SerializeField] private GameObject onEndRoot;
    [SerializeField] private ParticleSystem[] particleSystem;
    [SerializeField] private AudioSource[] audioSource;

    private void OnEnable() {
        var maxDuration = 0f;
        foreach (var ps in particleSystem) {
            ps.Play();
            if (maxDuration < ps.main.duration) {
                maxDuration = ps.main.duration;
            }
        }

        foreach (var audio in audioSource) {
            audio.Play();
            if (maxDuration < audio.clip.length) {
                maxDuration = audio.clip.length;
            }
        }

        StartCoroutine(End(maxDuration));
    }

    private IEnumerator End(float duration) {
        yield return new WaitForSeconds(duration);
        if (onEnd == OnEndMode.Nothing) yield break;
        if (onEnd == OnEndMode.Disable)
            onEndRoot.SetActive(false);
        else
            Destroy(onEndRoot);
    }
}