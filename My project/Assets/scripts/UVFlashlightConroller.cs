using UnityEngine;

public class UVFlashlightController : MonoBehaviour
{
    public Light uvLight;

    void OnEnable()
    {
        if (uvLight != null)
            uvLight.enabled = true;
    }

    void Update()
    {
        if (Time.timeScale <= 0f || FogCodePanel.IsModalOpen || FogInventoryHUD.IsJournalOpen)
            return;

        if (Input.GetKeyDown(KeyCode.F))
        {
            if (uvLight != null)
                uvLight.enabled = !uvLight.enabled;
        }

        CheckForUVClue();
    }

    void CheckForUVClue()
    {
        UVReveal[] clues = FindObjectsByType<UVReveal>(
            FindObjectsSortMode.None
        );

        foreach (UVReveal clue in clues)
        {
            clue.Hide();

            if (uvLight == null ||
                !uvLight.isActiveAndEnabled ||
                uvLight.range <= 0f ||
                uvLight.intensity <= 0f)
                continue;

            Vector3 directionToClue =
                clue.transform.position -
                uvLight.transform.position;

            float distance = directionToClue.magnitude;

            if (distance > uvLight.range)
                continue;

            float angle = Vector3.Angle(
                uvLight.transform.forward,
                directionToClue
            );

            float halfSpotAngle = uvLight.spotAngle / 2f;

            if (angle <= halfSpotAngle)
            {
                clue.Show();
            }
        }
    }
}