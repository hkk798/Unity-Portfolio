using UnityEngine;

// 挂在"雾体积"GameObject 上：自动把自己的位置/大小写入全局 Shader 变量
[ExecuteAlways]
public class FogVolume : MonoBehaviour
{
    [Header("雾密度")]
    [Range(0, 5)]
    public float density = 1f;

    static readonly int FogCenter = Shader.PropertyToID("_FogCenter");
    static readonly int FogSize = Shader.PropertyToID("_FogSize");

    void Update()
    {
        // 自动：位置 → 雾中心，缩放 → 雾尺寸（不用手填！）
        Shader.SetGlobalVector(FogCenter, transform.position);
        Shader.SetGlobalVector(FogSize, transform.localScale);
    }
}