using UnityEngine;

public class TorchStand : MonoBehaviour
{
    public int torchId;            // 1 to 4, unique per stand
    public Light flameLight;
    public ParticleSystem flame;
    public bool IsLit { get; private set; }

    float baseIntensity;

    void Awake()
    {
        if (flameLight) baseIntensity = flameLight.intensity;
    }

    void Start() { SetLit(false); }

    public void SetLit(bool lit)
    {
        IsLit = lit;
        if (flameLight) flameLight.enabled = lit;
        if (flame) { if (lit) flame.Play(); else flame.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); }
    }

    public void SetBrightness(float b)
    {
        if (flameLight) flameLight.intensity = baseIntensity * b;
    }
}