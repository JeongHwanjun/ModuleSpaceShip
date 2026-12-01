using System;
using System.Collections.Generic;
using UnityEngine;

public class ThrusterCalculator
{
    private const float GeometryTolerance = 0.000001f;
    private const float MinimumThrottle = 0.00001f;

    private readonly List<Thruster> thrusters = new();
    private readonly BoundedLeastSquaresSolver solver = new();
    private Vector3 positiveTargetScale;
    private Vector3 negativeTargetScale;
    private IReadOnlyList<ThrusterCommand> commands = Array.Empty<ThrusterCommand>();

    public IReadOnlyList<ThrusterCommand> GetCommands(Vector2 movement, float torque)
    {
        if (!float.IsFinite(movement.x) || !float.IsFinite(movement.y) || !float.IsFinite(torque))
        {
            movement = Vector2.zero;
            torque = 0f;
        }

        movement = Vector2.ClampMagnitude(movement, 1f);
        torque = Mathf.Clamp(torque, -1f, 1f);
        Vector3 target = new(
            movement.x * (movement.x >= 0f ? positiveTargetScale.x : negativeTargetScale.x),
            movement.y * (movement.y >= 0f ? positiveTargetScale.y : negativeTargetScale.y),
            torque * (torque >= 0f ? positiveTargetScale.z : negativeTargetScale.z));

        if (!solver.NeedsSolve(target)) return commands;

        if (target.Equals(Vector3.zero))
        {
            solver.Reset();
            commands = Array.Empty<ThrusterCommand>();
            return commands;
        }

        solver.Solve(target);
        var nextCommands = new List<ThrusterCommand>();
        for (int i = 0; i < thrusters.Count; i++)
        {
            float throttle = solver.GetThrottle(i);
            if (throttle > MinimumThrottle)
                nextCommands.Add(new ThrusterCommand(thrusters[i], throttle));
        }

        commands = nextCommands;
        return commands;
    }

    public void Rebuild(
        IReadOnlyList<Thruster> installedThrusters,
        Rigidbody2D body,
        float moveWeight = 1f,
        float turnWeight = 1f)
    {
        thrusters.Clear();
        commands = Array.Empty<ThrusterCommand>();
        var contributions = new List<Vector3>(installedThrusters.Count);
        Vector3 positiveCapacity = Vector3.zero;
        Vector3 negativeCapacity = Vector3.zero;
        Vector2 centerOfMass = body.worldCenterOfMass;

        foreach (Thruster thruster in installedThrusters)
        {
            if (!thruster) continue;
            float maxThrust = thruster.MaxThrust;
            if (!float.IsFinite(maxThrust) || maxThrust <= 0f) continue;

            Vector3 contribution = GetContribution(thruster.transform, body.transform, centerOfMass, maxThrust);
            thrusters.Add(thruster);
            contributions.Add(contribution);
            positiveCapacity += Vector3.Max(contribution, Vector3.zero);
            negativeCapacity += Vector3.Max(-contribution, Vector3.zero);
        }

        // 각 축의 최대 출력으로 오차의 단위를 맞추고, 양·음 입력에는 각각의 출력 한계를 적용한다.
        Vector3 capacity = Vector3.Max(positiveCapacity, negativeCapacity);
        float moveScale = Mathf.Sqrt(Mathf.Max(0f, moveWeight));
        float turnScale = Mathf.Sqrt(Mathf.Max(0f, turnWeight));
        Vector3 weights = new(moveScale, moveScale, turnScale);
        positiveTargetScale = Normalize(positiveCapacity, capacity, weights);
        negativeTargetScale = Normalize(negativeCapacity, capacity, weights);
        for (int i = 0; i < contributions.Count; i++)
            contributions[i] = Normalize(contributions[i], capacity, weights);

        solver.Configure(contributions);
    }

    private static Vector3 GetContribution(Transform thruster, Transform ship, Vector2 centerOfMass, float maxThrust)
    {
        Vector2 direction = ship.InverseTransformDirection(-thruster.up);
        // 직각 회전에서 발생하는 부동소수점 오차가 독립적인 출력 축으로 확대되는 것을 막는다.
        if (Mathf.Abs(direction.x) < GeometryTolerance) direction.x = 0f;
        if (Mathf.Abs(direction.y) < GeometryTolerance) direction.y = 0f;

        Vector2 force = direction * maxThrust;
        Vector2 arm = ship.InverseTransformDirection((Vector2)thruster.position - centerOfMass);
        float torque = arm.x * force.y - arm.y * force.x;
        // 추력선이 질량중심을 통과할 때도 좌표 변환 오차가 토크로 남을 수 있다.
        if (Mathf.Abs(torque) <= GeometryTolerance * arm.magnitude * maxThrust)
            torque = 0f;

        return new Vector3(force.x, force.y, torque);
    }

    private static Vector3 Normalize(Vector3 value, Vector3 capacity, Vector3 weights)
    {
        return new Vector3(
            capacity.x > 0f ? value.x / capacity.x * weights.x : 0f,
            capacity.y > 0f ? value.y / capacity.y * weights.y : 0f,
            capacity.z > 0f ? value.z / capacity.z * weights.z : 0f);
    }
}
