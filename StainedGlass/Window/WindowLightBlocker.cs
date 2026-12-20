// ============================================================
// WindowLightBlocker —— 挂在"要挡体积光的窗户"上的组件
//
// 无包围盒方案：相机中心用 transform.position，
// 相机 up 轴对齐窗户自身 up（旋转自动跟随），
// 取景框尺寸用 openingSize（世界单位，旋转不影响）。
// ============================================================
using UnityEngine;

public class WindowLightBlocker : MonoBehaviour
{
    [Tooltip("窗户开口尺寸（世界单位，宽×高）。在 Inspector 里对准窗户填")]
    public Vector2 openingSize = new Vector2(3f, 2f);

    [Tooltip("窗户的 MeshRenderer（默认取自身）")]
    public MeshRenderer targetRenderer;

    [Tooltip("透射率材质：用 Custom/WindowTransmittance 创建，D 贴图拖进 _BaseMap")]
    public Material transmittanceMaterial;

    private void Reset()
    {
        targetRenderer = GetComponent<MeshRenderer>();
    }
}
