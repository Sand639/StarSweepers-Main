using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

/// <summary>SpaceJunkPlayerSetup の「復活時間」（SpaceJunkPlayerSetup.cs から分けた部分）。</summary>
public partial class SpaceJunkPlayerSetup
{
    // ------------------------------------------------------------
    // 復活時間（ラウンド中に戻ったとき、しばらく動けない）
    // ------------------------------------------------------------

    /// <summary>
    /// **ラウンド中なら、復活時間のあいだ動けなくする。**（2026/9/22・大槻さん）
    /// R キーで戻るのを「逃げ」に使えないようにするため。ロビーでは止めない。
    /// </summary>
    private void StartRespawnLock()
    {
        if (SpaceJunkRound.Current == null || respawnLockSeconds <= 0f)
        {
            return;
        }

        respawnRemaining = respawnLockSeconds;
        if (IsFirstLocalPlayer)
        {
            LocalRespawnRemaining = respawnRemaining;
        }
        SetControlEnabled(false);

        // 復活の演出（2026/12/15・小野田さんの依頼）：
        // ホログラムの台の上に下から生まれる・頭の上に赤い数字・動けるようになってから Respawn Invincible Seconds の無敵
        PlayRespawnVisuals(this, respawnLockSeconds, respawnInvincibleSeconds);

        // ほかの人の画面にも同じ演出を出す（SweeperNetSync が配る）
        RespawnStarted?.Invoke(respawnLockSeconds);
    }

    /// <summary>
    /// 復活の見た目と無敵をこの体に出す（本人のPCと、ほかの人の体の両方で使う）。
    /// スタンは終わりにして、復活の無敵を始め、ホログラムの台と頭の上の数字を出す。
    /// </summary>
    public static void PlayRespawnVisuals(Component body, float lockSeconds, float invincibleAfter)
    {
        if (body == null || lockSeconds <= 0f)
        {
            return;
        }

        body.GetComponent<PlayerStun>()?.BeginRespawn(lockSeconds, invincibleAfter);
        SweeperRespawnEffect.For(body).Play(lockSeconds);
    }

    /// <summary>復活の演出と無敵を途中でやめる（新しいラウンドが始まったとき）。</summary>
    public static void StopRespawnVisuals(Component body)
    {
        if (body == null)
        {
            return;
        }

        body.GetComponent<PlayerStun>()?.EndRespawn();
        SweeperRespawnEffect existing = body.GetComponent<SweeperRespawnEffect>();
        if (existing != null)
        {
            existing.Stop();
        }
    }

    /// <summary>復活待ちを途中でやめる（新しいラウンドの始まり）。演出と無敵も止め、ほかの人の画面にも知らせる。</summary>
    private void CancelRespawnLock()
    {
        bool wasRespawning = respawnRemaining > 0f;
        respawnRemaining = 0f;
        if (IsFirstLocalPlayer)
        {
            LocalRespawnRemaining = 0f;
        }

        if (wasRespawning)
        {
            StopRespawnVisuals(this);
            RespawnStarted?.Invoke(0f);
        }
    }

    /// <summary>復活待ちの残りを減らし、0 になったら動けるように戻す（ラウンドが止まっていなければ）。</summary>
    private void TickRespawnLock()
    {
        if (respawnRemaining <= 0f)
        {
            return;
        }

        respawnRemaining -= Time.deltaTime;
        if (IsFirstLocalPlayer)
        {
            LocalRespawnRemaining = Mathf.Max(0f, respawnRemaining);
        }

        if (respawnRemaining <= 0f)
        {
            respawnRemaining = 0f;

            // **ラウンドが終わって結果を出している最中なら、戻さない**（ラウンドの係が止めているため）
            SetControlEnabled(SpaceJunkRound.PlayAllowed);
        }
    }

    /// <summary>移動（と、それに合わせて狙う・撃つ）を止める／戻す。</summary>
    private void SetControlEnabled(bool enabledState)
    {
        if (mover != null)
        {
            mover.enabled = enabledState;
        }
    }
}
