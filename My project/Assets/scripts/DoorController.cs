using System.Collections;
using UnityEngine;

public class DoorController : MonoBehaviour
{
    public float openAngle = 90f;     // use -90 if it swings the wrong way
    public float openTime = 1.5f;

    bool isOpen;

    public void Open()
    {
        if (isOpen) return;
        isOpen = true;
        Debug.Log("Door opening");
        StartCoroutine(Swing());
    }

    IEnumerator Swing()
    {
        Quaternion start = transform.localRotation;
        Quaternion end = start * Quaternion.Euler(0f, openAngle, 0f);
        float t = 0f;

        while (t < 1f)
        {
            t += Time.deltaTime / openTime;
            transform.localRotation = Quaternion.Slerp(start, end, t);
            yield return null;
        }

        transform.localRotation = end;
    }
}