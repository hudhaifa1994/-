using System;
using UnityEngine;

namespace MaN.Domain.Definitions
{
    /// <summary>
    /// حدود الهيكل التنظيمي وقواعد الميزانية (GDD §3.8).
    /// تُستخدم من BudgetValidator وArmyBuilder.
    /// </summary>
    [CreateAssetMenu(fileName = "ArmyStructureConfig", menuName = "MaN/Domain/Army Structure Config", order = 12)]
    public sealed class ArmyStructureConfig : ScriptableObject
    {
        [Header("حدود الألوية")]
        [SerializeField, Range(1, 8)] private int _minBrigades = 2;
        [SerializeField, Range(1, 8)] private int _maxBrigades = 6;

        [Header("حدود الكتائب لكل لواء")]
        [SerializeField, Range(1, 6)] private int _minBattalionsPerBrigade = 3;
        [SerializeField, Range(1, 6)] private int _maxBattalionsPerBrigade = 5;

        [Header("حدود السرايا لكل كتيبة")]
        [SerializeField, Range(1, 6)] private int _minCompaniesPerBattalion = 3;
        [SerializeField, Range(1, 6)] private int _maxCompaniesPerBattalion = 5;

        [Header("حدود الفصائل لكل سرية")]
        [SerializeField, Range(1, 6)] private int _minPlatoonsPerCompany = 2;
        [SerializeField, Range(1, 6)] private int _maxPlatoonsPerCompany = 4;

        [Header("الميزانية")]
        [SerializeField, Range(2000, 25000)] private int _defaultBudgetPoints = 10000;
        [SerializeField, Range(0, 30)] private int _maxImbalancePercent = 15;
        [SerializeField, Range(0, 10)] private int _warningImbalancePercent = 5;

        [Header("قواعد الجاهزية")]
        [SerializeField, Range(0, 100)] private int _minimumReadinessToStart = 30;
        [SerializeField, Range(0, 100)] private int _minimumSupplyToStart = 20;
        [SerializeField, Range(0, 100)] private int _minimumMoraleToStart = 25;

        public int MinBrigades => _minBrigades;
        public int MaxBrigades => _maxBrigades;
        public int MinBattalionsPerBrigade => _minBattalionsPerBrigade;
        public int MaxBattalionsPerBrigade => _maxBattalionsPerBrigade;
        public int MinCompaniesPerBattalion => _minCompaniesPerBattalion;
        public int MaxCompaniesPerBattalion => _maxCompaniesPerBattalion;
        public int MinPlatoonsPerCompany => _minPlatoonsPerCompany;
        public int MaxPlatoonsPerCompany => _maxPlatoonsPerCompany;
        public int DefaultBudgetPoints => _defaultBudgetPoints;
        public int MaxImbalancePercent => _maxImbalancePercent;
        public int WarningImbalancePercent => _warningImbalancePercent;
        public int MinimumReadinessToStart => _minimumReadinessToStart;
        public int MinimumSupplyToStart => _minimumSupplyToStart;
        public int MinimumMoraleToStart => _minimumMoraleToStart;

        public bool IsValid(out string error)
        {
            if (_minBrigades > _maxBrigades) { error = "minBrigades > maxBrigades"; return false; }
            if (_minBattalionsPerBrigade > _maxBattalionsPerBrigade) { error = "minBattalions > maxBattalions"; return false; }
            if (_minCompaniesPerBattalion > _maxCompaniesPerBattalion) { error = "minCompanies > maxCompanies"; return false; }
            if (_minPlatoonsPerCompany > _maxPlatoonsPerCompany) { error = "minPlatoons > maxPlatoons"; return false; }
            if (_defaultBudgetPoints < 2000) { error = "defaultBudgetPoints < 2000"; return false; }
            if (_warningImbalancePercent > _maxImbalancePercent) { error = "warningImbalance > maxImbalance"; return false; }
            error = null;
            return true;
        }
    }
}
