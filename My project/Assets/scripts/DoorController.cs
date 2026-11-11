using System.Collections;
using UnityEngine;

public class DoorController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform hinge;

    [Header("Settings")]
    [SerializeField] private float openAngle = 90f;
    [SerializeField] private float speed = 3f;
    [SerializeField] private float interactDistance = 2.5f;
    [SerializeField] private KeyCode interactKey = KeyCode.E;
    [SerializeField] private bool openAwayFromPlayer = true;

    private Quaternion closedRotation;
    private bool isOpen;
    private Transform player;
    private Coroutine moveRoutine;

    private void Awake()
    {
        closedRotation = hinge.localRotation;

        GameObject p = GameObject.FindGameObjectWithTag("Player");
        if (p != null) player = p.transform;
    }

    private void Update()
    {
        if (player == null) return;

        // Flat distance (ignores height) from the door root to the player
        Vector3 offset = player.position - transform.position;
        offset.y = 0f;

        if (offset.magnitude <= interactDistance && Input.GetKeyDown(interactKey))
            Toggle();
    }

    public void Toggle()
    {
        float direction = 1f;

        if (!isOpen && openAwayFromPlayer && player != null && hinge.childCount > 0)
        {
            // Direction from the hinge to the middle of the leaf
            Vector3 toLeaf = hinge.GetChild(0).position - hinge.position;
            toLeaf.y = 0f;

            Vector3 toPlayer = player.position - hinge.position;
            toPlayer.y = 0f;

            // The way the free edge of the door would swing with a positive angle
            Vector3 sweep = Vector3.Cross(Vector3.up, toLeaf);

            // If that swings toward the player, go the other way
            direction = Vector3.Dot(sweep, toPlayer) > 0f ? -1f : 1f;
        }

        Quaternion target = isOpen
            ? closedRotation
            : closedRotation * Quaternion.Euler(0f, direction * openAngle, 0f);

        isOpen = !isOpen;

        if (moveRoutine != null) StopCoroutine(moveRoutine);
        moveRoutine = StartCoroutine(RotateTo(target));
    }

    private IEnumerator RotateTo(Quaternion target)
    {
        while (Quaternion.Angle(hinge.localRotation, target) > 0.1f)
        {
            hinge.localRotation = Quaternion.Slerp(hinge.localRotation, target, Time.deltaTime * speed);
            yield return null;
        }
        hinge.localRotation = target;
    }
}