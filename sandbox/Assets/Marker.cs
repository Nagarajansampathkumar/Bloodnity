using UnityEngine;
public sealed class Marker : MonoBehaviour
{
    public int ticks;
    public float SpinSpeed { get; private set; } = 60f;
    public void SetSpinSpeed(float degreesPerSecond)
    {
        if (!float.IsFinite(degreesPerSecond) || degreesPerSecond<0 || degreesPerSecond>360)
            throw new System.ArgumentOutOfRangeException(nameof(degreesPerSecond));
        SpinSpeed=degreesPerSecond;
    }
    public static event System.Action<float> Frame;
    void Start() => Application.targetFrameRate = 60;
    void Update()
    {
        ticks++;
        Frame?.Invoke(Time.unscaledDeltaTime*1000f);
        transform.position = new Vector3(3*Mathf.Sin(Time.time),0,0);
        transform.Rotate(0,SpinSpeed*Time.deltaTime,0);
    }
    void OnGUI() => GUI.Label(new Rect(20,20,400,35), $"Bloodnity    {Time.time:F1}s    ·    {ticks} ticks    ·    {SpinSpeed:0.##}°/s");
}
