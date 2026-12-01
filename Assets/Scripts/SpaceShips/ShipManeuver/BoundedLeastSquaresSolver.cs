using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>각 계수가 0~1 범위인 가중 힘·토크 최소제곱 문제를 푼다.</summary>
internal sealed class BoundedLeastSquaresSolver
{
    private const int MaxSweeps = 32;
    private const float ThrottleTolerance = 0.000001f;

    private Vector3[] columns = Array.Empty<Vector3>();
    private float[] inverseSquaredLengths = Array.Empty<float>();
    private float[] throttles = Array.Empty<float>();
    private Vector3 previousTarget;
    private bool converged = true;

    public void Configure(IReadOnlyList<Vector3> contributions)
    {
        columns = new Vector3[contributions.Count];
        inverseSquaredLengths = new float[contributions.Count];
        throttles = new float[contributions.Count];
        for (int i = 0; i < contributions.Count; i++)
        {
            Vector3 column = contributions[i];
            columns[i] = column;
            float squaredLength = column.sqrMagnitude;
            if (squaredLength > 0f)
                inverseSquaredLengths[i] = 1f / squaredLength;
        }

        previousTarget = Vector3.zero;
        converged = true;
    }

    public float GetThrottle(int index) => throttles[index];

    public bool NeedsSolve(Vector3 target) => !converged || !previousTarget.Equals(target);

    public void Reset()
    {
        Array.Clear(throttles, 0, throttles.Length);
        previousTarget = Vector3.zero;
        converged = true;
    }

    public void Solve(Vector3 target)
    {
        Vector3 residual = InitializeResidual(target);
        previousTarget = target;
        converged = false;

        for (int sweep = 0; sweep < MaxSweeps; sweep++)
        {
            for (int i = 0; i < columns.Length; i++)
            {
                float nextThrottle = GetOptimalThrottle(i, residual);
                residual -= columns[i] * (nextThrottle - throttles[i]);
                throttles[i] = nextThrottle;
            }

            // 모든 좌표를 갱신한 뒤, 출력 경계를 고려해 더 움직일 수 있는 좌표가 있는지 확인한다.
            if (!IsConverged(residual)) continue;

            converged = true;
            break;
        }
    }

    private Vector3 InitializeResidual(Vector3 target)
    {
        // 같은 방향에서 입력이 줄면 이전 해도 줄이고, 직교하거나 반대인 입력에서는 0에서 시작한다.
        float previousLength = previousTarget.sqrMagnitude;
        float warmStartScale = previousLength > 0f
            ? Mathf.Clamp01(Vector3.Dot(target, previousTarget) / previousLength)
            : 0f;
        Vector3 residual = target;
        for (int i = 0; i < columns.Length; i++)
        {
            throttles[i] *= warmStartScale;
            residual -= columns[i] * throttles[i];
        }

        return residual;
    }

    private float GetOptimalThrottle(int index, Vector3 residual)
    {
        float adjustment = Vector3.Dot(columns[index], residual) * inverseSquaredLengths[index];
        return Mathf.Clamp01(throttles[index] + adjustment);
    }

    private bool IsConverged(Vector3 residual)
    {
        for (int i = 0; i < columns.Length; i++)
        {
            if (Mathf.Abs(GetOptimalThrottle(i, residual) - throttles[i]) > ThrottleTolerance)
                return false;
        }

        return true;
    }
}
