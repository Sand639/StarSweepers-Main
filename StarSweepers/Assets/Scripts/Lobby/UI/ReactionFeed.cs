using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// **画面の端に「名前＋スタンプ」を並べて出す。**（試作・2026/10/21）
///
/// マリオパーティのように、誰かがリアクションを選ぶと、画面の右端に
///
///     yziku100  （ありがと）
///
/// のような札が横から滑り込み、少しの間出て消える。新しいものほど上に積む。
/// 試合中は全体を映すカメラになり、頭の上のアイコン（<see cref="ReactionBubble"/>）が見づらいので、こちらで見せる。
///
/// 札の見た目は `Prefabs/UI/ReactionCard.prefab`（<see cref="ReactionCard"/>）。出すのは <see cref="ReactionRelay"/>。
/// </summary>
public class ReactionFeed : MonoBehaviour
{
    [Tooltip("札を出しておく秒数")]
    [SerializeField] private float displaySeconds = 3.5f;

    [Tooltip("一度に並べる札の数（多いと古いものから消す）")]
    [SerializeField] private int maxCards = 5;

    [Tooltip("札が滑り込む・出ていく秒数")]
    [SerializeField] private float slideSeconds = 0.2f;

    [Header("置き場所（1920x1080 の画面での大きさ）")]
    [Tooltip("いちばん上の札の位置（画面の右端からの距離・画面の上下の真ん中からの高さ）")]
    [SerializeField] private Vector2 firstCardOffset = new Vector2(24f, 160f);

    [Tooltip("札と札のすき間")]
    [SerializeField] private float spacing = 10f;

    [Header("プレハブの部品")]
    [Tooltip("札を並べる所（同じプレハブの中の ReactionFeedCanvas/Area）")]
    [SerializeField] private RectTransform area;

    [Tooltip("札1枚のプレハブ。大きさ・色・文字はこのプレハブで変える")]
    [SerializeField] private ReactionCard cardPrefab;

    /// <summary>出ている札1枚ぶん。</summary>
    private class Card
    {
        public ReactionCard View;
        public float ShownAt;
        public float CurrentY;
    }

    private readonly List<Card> cards = new List<Card>();
    private void OnDisable()
    {
        foreach (Card card in cards)
        {
            if (card.View != null)
            {
                Destroy(card.View.gameObject);
            }
        }
        cards.Clear();
    }

    /// <summary>**札を1枚出す。** いちばん上に積み、多すぎたら古いものを消す。</summary>
    public void Show(string playerName, ReactionEntry entry)
    {
        if (entry == null)
        {
            return;
        }

        Card card = new Card { View = Instantiate(cardPrefab, area), ShownAt = Time.unscaledTime };
        card.View.Set(playerName, entry);
        cards.Insert(0, card);

        while (cards.Count > Mathf.Max(1, maxCards))
        {
            Card oldest = cards[cards.Count - 1];
            cards.RemoveAt(cards.Count - 1);
            Destroy(oldest.View.gameObject);
        }

        // 新しい札は、いちばん上の位置から出す（ほかの札は Update でなめらかに下がる）
        card.CurrentY = TargetY(0);
        Update();
    }

    private void Update()
    {
        float now = Time.unscaledTime;
        for (int i = cards.Count - 1; i >= 0; i--)
        {
            Card card = cards[i];
            float age = now - card.ShownAt;
            if (age >= displaySeconds)
            {
                cards.RemoveAt(i);
                Destroy(card.View.gameObject);
            }
        }

        for (int i = 0; i < cards.Count; i++)
        {
            Card card = cards[i];
            float age = now - card.ShownAt;

            // 入るときと出るとき：右の画面の外から滑る
            float slideIn = slideSeconds > 0f ? Mathf.Clamp01(age / slideSeconds) : 1f;
            float slideOut = slideSeconds > 0f ? Mathf.Clamp01((displaySeconds - age) / slideSeconds) : 1f;
            float shown = EaseOut(Mathf.Min(slideIn, slideOut));
            float x = -firstCardOffset.x + (1f - shown) * (cardPrefab.Size.x + firstCardOffset.x);

            card.CurrentY = Mathf.Lerp(card.CurrentY, TargetY(i), 1f - Mathf.Exp(-15f * Time.unscaledDeltaTime));
            card.View.Place(new Vector2(x, card.CurrentY), shown);
        }
    }

    /// <summary>上から i 番目の札の高さ（画面の上下の真ん中から）。</summary>
    private float TargetY(int index)
    {
        return firstCardOffset.y - index * (cardPrefab.Size.y + spacing);
    }

    private static float EaseOut(float t)
    {
        return 1f - (1f - t) * (1f - t);
    }
}
