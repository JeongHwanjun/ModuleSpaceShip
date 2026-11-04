using System.Collections.Generic;
using Unity;
using UnityEngine;

public class ThrusterCalculator
{
    private const float MinScoreToFire = 0.1f;

    private readonly Dictionary<ThrustIntentKey, List<ThrusterCommand>> cache = new();

    // cache를 대체할 용도
    private readonly Dictionary<Thruster, Vector3> newCache = new();
    // 추진기별로 "해당 방향에 얼마나 기여하는지"를 기록한 Score를 반환함
    // 실제 GetCommands 호출시엔 "입력 벡터"가 들어온다(movement와 torque를 합쳐서)
    // 모든 Thruster를 순회하면서 Score * Input 의 모든 값의 총합이 양수라면(이득이 된다면) 작동

    public IReadOnlyList<ThrusterCommand> GetCommands(Vector2 movement, float torque)
    {
        // newCache의 모든 Thruster를 순회하여 조건을 만족하는 Thruster만 List로 만들어서 반환하도록 작성해야 함
        ThrustIntentKey key = ToKey(movement, torque);

        if (cache.TryGetValue(key, out var commands))
            return commands;

        return System.Array.Empty<ThrusterCommand>();
    }

    public void Rebuild(
        IReadOnlyList<Thruster> thrusters,
        Vector2 centerOfMassLocal,
        float moveWeight = 1f,
        float turnWeight = 1f)
    {
        newCache.Clear();
        foreach(Thruster thruster in thrusters)
        {
            Vector3 score = Vector3.zero;
            Vector2 thrusterDirection = thruster.localForceDirection;
            // X방향을 비교하여 우측이라면 Score의 X값은 1, 좌측이라면 -1, 상관없다면 0
            // Y방향을 비교하여 상향이라면 Score의 Y값은 1, 하향이라면 -1, 상관없다면 0
            // 회전은 따로 외적을 통해 구한 스칼라값을 그대로 채용함(양수면 반시계, 음수면 시계, 0이면 회전과 무관함)
            // X방향 기여도 결정
            if(thrusterDirection.x > 0) score.x = 1;
            else if(thrusterDirection.x < 0) score.x = -1;
            else score.x = 0;
            // Y방향 기여도 결정
            if(thrusterDirection.y > 0) score.y = 1;
            else if(thrusterDirection.y < 0) score.y = -1;
            else score.y = 0;
            // 회전 기여도 결정
            Vector2 r = thruster.localPosition - centerOfMassLocal;
            float torque = Cross2D(r, thrusterDirection);
            score.z = torque;

            if(!newCache.TryAdd(thruster, score))
            {
                Debug.LogError($"[ThrusterCalculator] Dictionary Addition Failed : {thruster.name}");
            }
        }
        
    }

    private static ThrustIntentKey ToKey(Vector2 movement, float torque)
    {
        int moveX = QuantizeAxis(movement.x);
        int moveY = QuantizeAxis(movement.y);
        int turn = QuantizeAxis(torque);

        return new ThrustIntentKey(moveX, moveY, turn);
    }

    private static int QuantizeAxis(float value)
    {
        if (value > 0.5f)
            return 1;

        if (value < -0.5f)
            return -1;

        return 0;
    }

    private static float Cross2D(Vector2 a, Vector2 b)
    {
        return a.x * b.y - a.y * b.x;
    }
}