using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

/// <summary>
/// Put this on the Player. The player dies after `hitsToDie` hits and the death scene loads.
/// Add the death scene to File > Build Profiles (or Build Settings) > Scene List.
/// Shows a CoD-style blood frame on every hit if a DamageVignette is in the scene.
/// </summary>
public class PlayerHealth : MonoBehaviour
{
    [Header("Health")]
    public int hitsToDie = 2;
    [Tooltip("Seconds of invulnerability after being hit, so one swing can't count twice.")]
    public float invulnerableTime = 1f;

    [Header("Blood Screen")]
    [Tooltip("How much blood stays on screen (with a heartbeat pulse) while wounded. Grows with each hit. 0 = only flash on hit.")]
    [Range(0f, 1f)] public float woundedBlood = 0.5f;

    [Header("Death")]
    [Tooltip("Exact name of the death scene (must be in the build scene list).")]
    public string deathSceneName = "DeathScene";
    [Tooltip("Pause before loading the death scene (time for a scream / fade / camera drop).")]
    public float deathDelay = 1.5f;
    [Tooltip("Scripts to disable on death, e.g. your movement and mouse-look scripts.")]
    public MonoBehaviour[] disableOnDeath;

    [Header("Events (optional: hook up sounds, screen flash, UI)")]
    public UnityEvent onHit;
    public UnityEvent onDeath;

    public int HitsTaken { get; private set; }
    public bool IsDead { get; private set; }

    float lastHitTime = -999f;

    public void TakeHit()
    {
        if (IsDead) return;
        if (Time.time - lastHitTime < invulnerableTime) return;

        lastHitTime = Time.time;
        HitsTaken++;
        onHit?.Invoke();

        // Blood frame: flash on the hit, then stay a bit bloody the closer you are to death.
        if (DamageVignette.Instance != null)
        {
            DamageVignette.Instance.Flash();
            DamageVignette.Instance.SetBaseline((float)HitsTaken / hitsToDie * woundedBlood);
        }

        if (HitsTaken >= hitsToDie) Die();
    }

    void Die()
    {
        IsDead = true;
        foreach (var s in disableOnDeath) if (s != null) s.enabled = false;

        // Screen fully bloody during the death delay.
        if (DamageVignette.Instance != null) DamageVignette.Instance.SetBaseline(1f);

        CarnivalProgressManager.RecordDeathCheckpoint();
        onDeath?.Invoke();
        StartCoroutine(LoadDeathScene());
    }

    IEnumerator LoadDeathScene()
    {
        yield return new WaitForSeconds(deathDelay);
        Cursor.lockState = CursorLockMode.None;   // so the player can click buttons in the death scene
        Cursor.visible = true;
        if (!FogSceneTransition.TryLoadMonsterDeath(deathSceneName))
            SceneManager.LoadScene(deathSceneName);
    }
}