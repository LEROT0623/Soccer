using UnityEngine;
using UnityEngine.UI;

public class SwordEnhance : MonoBehaviour
{
    [Header("UI")]
    public Text levelText;
    public Text goldText;
    public Text logText;
    public Button enhanceButton;
    public Button sellButton;

    [Header("설정")]
    public int gold = 10000;
    public int maxLevel = 15;

    int level = 0;

    // 단계별 성공 확률(%) / 강화 비용 / 판매가
    int SuccessRate() => Mathf.Max(5, 100 - level * 7);
    int Cost() => 100 + level * 150;
    int SellPrice() => 50 * (level + 1) * (level + 1);
    int DestroyRate() => level >= 8 ? (level - 7) * 5 : 0; // 8강부터 파괴 확률

    void Start()
    {
        enhanceButton.onClick.AddListener(Enhance);
        sellButton.onClick.AddListener(Sell);
        Refresh("검을 강화해보자!");
    }

    void Enhance()
    {
        if (level >= maxLevel) { Refresh("이미 최대 강화!"); return; }
        if (gold < Cost()) { Refresh("골드가 부족해요."); return; }

        gold -= Cost();

        if (Random.Range(0, 100) < SuccessRate())
        {
            level++;
            Refresh($"강화 성공! +{level}");
        }
        else if (Random.Range(0, 100) < DestroyRate())
        {
            level = 0;
            Refresh("검이 파괴되었다... +0으로 초기화");
        }
        else
        {
            Refresh("강화 실패. 단계 유지");
        }
    }

    void Sell()
    {
        if (level == 0) { Refresh("+0 검은 팔 수 없어요."); return; }
        gold += SellPrice();
        level = 0;
        Refresh("판매 완료! 새 검 지급");
    }

    void Refresh(string msg)
    {
        levelText.text = $"+{level} 검 (성공 {SuccessRate()}%)";
        goldText.text = $"골드: {gold} (비용 {Cost()})";
        logText.text = msg;
        enhanceButton.interactable = level < maxLevel;
    }
}
