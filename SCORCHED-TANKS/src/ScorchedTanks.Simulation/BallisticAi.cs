namespace ScorchedTanks.Simulation;

public static class BallisticAi
{
    public static AiShotSolution ComputeShot(
        ScorchedSession session,
        TankState shooter,
        AiDifficulty difficulty,
        Random rng)
    {
        var enemies = session.Tanks.Where(t => t.Alive && t.Id != shooter.Id).ToList();
        if (enemies.Count == 0)
        {
            return new AiShotSolution(45f, 55f, WeaponId.StandardShell, 999f);
        }

        // Choose closest or weakest enemy
        TankState target = difficulty == AiDifficulty.Balistico
            ? enemies.OrderBy(e => e.Hp).ThenBy(e => MathF.Abs(e.X - shooter.X)).First()
            : enemies.OrderBy(e => MathF.Abs(e.X - shooter.X)).First();

        WeaponId chosenWeapon = PickWeapon(shooter, target, difficulty, rng);
        var def = WeaponCatalog.Get(chosenWeapon);

        // If Laser has clear shot, aim directly!
        if (chosenWeapon == WeaponId.TacticalLaser)
        {
            float dx = target.X - shooter.X;
            float dy = (shooter.Y - 7f) - (target.Y - 6f);
            float directAngle = MathF.Atan2(dy, dx) * (180f / MathF.PI);
            if (directAngle < 0f) directAngle += 360f;
            float clamped = Math.Clamp(directAngle, 0f, 180f);
            float jitter = difficulty switch
            {
                AiDifficulty.Iniciado => (float)((rng.NextDouble() * 2.0 - 1.0) * 6.5),
                AiDifficulty.Artillero => (float)((rng.NextDouble() * 2.0 - 1.0) * 2.5),
                _ => 0f
            };
            return new AiShotSolution(Math.Clamp(clamped + jitter, 0f, 180f), 90f, chosenWeapon, 0f);
        }

        bool targetRight = target.X >= shooter.X;
        float bestAngle = targetRight ? 48f : 132f;
        float bestPower = 60f;
        float bestDist = float.MaxValue;

        // Iterative artillery bracketing using per-tank shot memory against the same target
        bool hasMemory = shooter.AiMemory != null &&
                         shooter.AiMemory.TargetTankId == target.Id &&
                         MathF.Abs(shooter.AiMemory.LastMissX) > 4f;
        if (hasMemory)
        {
            var mem = shooter.AiMemory!;
            float dir = targetRight ? 1f : -1f;
            float shortfallPx = -mem.LastMissX * dir; // >0 means last shot fell short, <0 overshot
            float powerNudge = Math.Clamp(shortfallPx * 0.085f, -22f, 22f);
            float angleNudge = Math.Clamp(shortfallPx * 0.015f, -6f, 6f) * (targetRight ? -1f : 1f);
            bestAngle = Math.Clamp(mem.LastAngle + angleNudge, targetRight ? 18f : 98f, targetRight ? 82f : 162f);
            bestPower = Math.Clamp(mem.LastPower + powerNudge, SimulationConstants.MinPower, SimulationConstants.MaxPower);
            bestDist = SimulateMinDistance(session, shooter, target, def, bestAngle, bestPower);

            // Narrow refinement centered on bracketed solution
            float baseA = bestAngle;
            float baseP = bestPower;
            float step = difficulty == AiDifficulty.Balistico ? 1f : 2f;
            for (float da = -6f; da <= 6f; da += step)
            {
                for (float dp = -8f; dp <= 8f; dp += step)
                {
                    float a = Math.Clamp(baseA + da, 0f, 180f);
                    float p = Math.Clamp(baseP + dp, SimulationConstants.MinPower, SimulationConstants.MaxPower);
                    float dist = SimulateMinDistance(session, shooter, target, def, a, p);
                    if (dist < bestDist)
                    {
                        bestDist = dist;
                        bestAngle = a;
                        bestPower = p;
                    }
                }
            }
        }
        else
        {
            float angleMin = targetRight ? 18f : 98f;
            float angleMax = targetRight ? 82f : 162f;
            float angleStep = difficulty == AiDifficulty.Balistico ? 4f : 7f;
            float powerStep = difficulty == AiDifficulty.Balistico ? 4f : 6f;

            for (float angle = angleMin; angle <= angleMax; angle += angleStep)
            {
                for (float power = 20f; power <= 98f; power += powerStep)
                {
                    float dist = SimulateMinDistance(session, shooter, target, def, angle, power);
                    if (dist < bestDist)
                    {
                        bestDist = dist;
                        bestAngle = angle;
                        bestPower = power;
                    }
                }
            }

            // Local refinement pass for Artillero & Balístico
            if (difficulty != AiDifficulty.Iniciado)
            {
                float baseAngle = bestAngle;
                float basePower = bestPower;
                float refineStep = difficulty == AiDifficulty.Balistico ? 1f : 2f;
                for (float da = -5f; da <= 5f; da += refineStep)
                {
                    for (float dp = -5f; dp <= 5f; dp += refineStep)
                    {
                        float a = Math.Clamp(baseAngle + da, 0f, 180f);
                        float p = Math.Clamp(basePower + dp, SimulationConstants.MinPower, SimulationConstants.MaxPower);
                        float dist = SimulateMinDistance(session, shooter, target, def, a, p);
                        if (dist < bestDist)
                        {
                            bestDist = dist;
                            bestAngle = a;
                            bestPower = p;
                        }
                    }
                }
            }
        }

        // Controlled scatter by difficulty (tighter on bracketed follow-up shots)
        float memScale = hasMemory ? 0.55f : 1.0f;
        float angleScatter = difficulty switch
        {
            AiDifficulty.Iniciado => 10.5f,
            AiDifficulty.Artillero => 4.2f,
            AiDifficulty.Balistico => 0.8f,
            _ => 4.0f
        } * memScale;
        float powerScatter = difficulty switch
        {
            AiDifficulty.Iniciado => 11.5f,
            AiDifficulty.Artillero => 4.5f,
            AiDifficulty.Balistico => 0.9f,
            _ => 4.0f
        } * memScale;

        float finalAngle = Math.Clamp(bestAngle + (float)((rng.NextDouble() * 2.0 - 1.0) * angleScatter), 0f, 180f);
        float finalPower = Math.Clamp(bestPower + (float)((rng.NextDouble() * 2.0 - 1.0) * powerScatter),
            SimulationConstants.MinPower, SimulationConstants.MaxPower);

        return new AiShotSolution(finalAngle, finalPower, chosenWeapon, bestDist);
    }

    private static WeaponId PickWeapon(TankState shooter, TankState target, AiDifficulty difficulty, Random rng)
    {
        if (difficulty == AiDifficulty.Iniciado && rng.NextDouble() < 0.72)
        {
            return WeaponId.StandardShell;
        }

        float dist = MathF.Abs(target.X - shooter.X);
        if (shooter.GetAmmo(WeaponId.TacticalNuke) > 0 && dist > 160f && rng.NextDouble() < 0.35)
        {
            return WeaponId.TacticalNuke;
        }
        if (shooter.GetAmmo(WeaponId.MirvCluster) > 0 && dist > 190f && rng.NextDouble() < 0.45)
        {
            return WeaponId.MirvCluster;
        }
        if (shooter.GetAmmo(WeaponId.RailRifle) > 0 && rng.NextDouble() < 0.35)
        {
            return WeaponId.RailRifle;
        }
        if (shooter.GetAmmo(WeaponId.HeavyMortar) > 0 && rng.NextDouble() < 0.45)
        {
            return WeaponId.HeavyMortar;
        }
        if (shooter.GetAmmo(WeaponId.BunkerBuster) > 0 && rng.NextDouble() < 0.35)
        {
            return WeaponId.BunkerBuster;
        }
        if (shooter.GetAmmo(WeaponId.Roller) > 0 && rng.NextDouble() < 0.30)
        {
            return WeaponId.Roller;
        }
        if (shooter.GetAmmo(WeaponId.TacticalLaser) > 0 && rng.NextDouble() < 0.28)
        {
            return WeaponId.TacticalLaser;
        }
        return WeaponId.StandardShell;
    }

    private static float SimulateMinDistance(
        ScorchedSession session,
        TankState shooter,
        TankState target,
        WeaponDef def,
        float angleDeg,
        float power)
    {
        float rad = angleDeg * (MathF.PI / 180f);
        float x = shooter.X + MathF.Cos(rad) * SimulationConstants.BarrelLength;
        float y = (shooter.Y - 7f) - MathF.Sin(rad) * SimulationConstants.BarrelLength;
        float speed = power * SimulationConstants.PowerToSpeedScale * def.SpeedMultiplier;
        float vx = MathF.Cos(rad) * speed;
        float vy = -MathF.Sin(rad) * speed;
        float g = session.Gravity * def.GravityScale;
        float dt = 0.045f;
        float tx = target.X;
        float ty = target.Y - 6f;

        float best = float.MaxValue;
        for (int step = 0; step < 190; step++)
        {
            vx += session.Wind * SimulationConstants.WindToAccelScale * def.WindScale * dt;
            vy += g * dt;
            x += vx * dt;
            y += vy * dt;

            if (x < -10 || x > session.Width + 10 || y > session.Height + 10)
            {
                break;
            }

            float dx = x - tx;
            float dy = y - ty;
            float d = MathF.Sqrt(dx * dx + dy * dy);
            if (d < best) best = d;
            if (d <= 12f) return d;

            if (y >= 0 && session.IsSolid((int)Math.Round(x), (int)Math.Round(y)))
            {
                return d;
            }
        }
        return best;
    }
}
