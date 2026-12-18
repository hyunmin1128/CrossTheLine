using Unity.Cinemachine;
using UnityEngine;

public sealed class MainSceneCameraRange : CinemachineExtension
{
    [SerializeField] SpriteRenderer firstBackground, lastBackground;
    [SerializeField, Min(0)] float leftInset;

    protected override void PostPipelineStageCallback(
        CinemachineVirtualCameraBase camera, CinemachineCore.Stage stage, ref CameraState state, float deltaTime)
    {
        if (stage != CinemachineCore.Stage.Finalize || !firstBackground || !lastBackground) return;
        var min = firstBackground.bounds.min;
        var max = lastBackground.bounds.max;
        float halfHeight = state.Lens.OrthographicSize;
        // Main scenes use the 320 x 180 reference frame regardless of the window aspect.
        float halfWidth = halfHeight * (320f / 180f);
        var position = state.GetCorrectedPosition();
        var clamped = position;
        clamped.x = ClampCenter(position.x, min.x + leftInset, max.x, halfWidth);
        clamped.y = ClampCenter(position.y, min.y, max.y, halfHeight);
        state.PositionCorrection += clamped - position;
    }

    static float ClampCenter(float center, float min, float max, float halfExtent) =>
        max - min <= halfExtent * 2 ? (min + max) * .5f : Mathf.Clamp(center, min + halfExtent, max - halfExtent);
}
