using System.Collections.Generic;
using System;
using System.Linq;
using Newtonsoft.Json;

[Serializable]
public class AuthTokenData
{
    public string cookie;
    public string socketURL;
    public string nameSpace;
}

[Serializable]
public class MessageData
{
    public string type;
    public Data payload = new();
}

[Serializable]
public class Data
{
    public int betIndex;
}

[Serializable]
public class JackpotOpenRequest
{
    public string type = "JACKPOT_OPEN";
    public JackpotOpenPayload payload = new JackpotOpenPayload();
}

[Serializable]
public class JackpotOpenPayload
{
    public string tier;
}

// InIt Data Classes

[Serializable]
public class Values
{
    public string miniJackpot { get; set; }
    public string minorJackpot { get; set; }
    public string majorJackpot { get; set; }
    public string grandJackpot { get; set; }
}


[Serializable]
public class JackpotData
{
    public Values values { get; set; }
}

[Serializable]
public class BalanceSyncPayload
{
    public double balance;
}

// Root Class

[Serializable]
public class Root
{
    //init Data
    public string id { get; set; }
    public GameData gameData { get; set; }
    public Features features { get; set; }
    public UiData uiData { get; set; }
    public JackpotData jackpotData { get; set; }
    public Values values { get; set; }

    // Common Data
    public Player player { get; set; }

    // Result Data
    public bool success { get; set; }
    public List<List<string>> matrix { get; set; }
    public Payload payload { get; set; }

}

// Init Data Classes

[Serializable]
public class GameData
{
    public List<List<int>> lines { get; set; }
    public List<double> bets { get; set; }
    public int totalLines { get; set; }
}

[Serializable]
public class Player
{
    public double balance { get; set; }
}

[Serializable]
public class Features
{
    public BucksPays bucksPays { get; set; }
    // jackpotBonus / jackpots config is not read: the bonus result carries what the client shows.
}

[Serializable]
public class BucksPays
{
    public bool enabled { get; set; }
    public StarValues redStar { get; set; }
    public StarValues yellowStar { get; set; }
    public StarValues greenStar { get; set; }
}

/// <summary>Possible multipliers of one star colour; a star's cash value is multiplier x total bet.</summary>
[Serializable]
public class StarValues
{
    public List<double> values { get; set; }
    public List<int> weights { get; set; }
    public double minMultiplier { get; set; }
    public double maxMultiplier { get; set; }
}

[Serializable]
public class UiData
{
    public Paylines paylines { get; set; }
}

[Serializable]
public class Paylines
{
    public List<Symbol> symbols { get; set; }
}

[Serializable]
public class Symbol
{
    public int id { get; set; }
    public string name { get; set; }
    public List<int> multiplier { get; set; }
    public string description { get; set; } // "blank", "bucks", "scatter", "bonus"
}

// Result Data Classes

[Serializable]
public class Payload
{
    public double betAmountPerLine { get; set; }
    public double totalBetAmount { get; set; }
    public double winAmount { get; set; }
    public double linesWinAmount { get; set; }
    public double grandTotalWin { get; set; }
    public BucksPaysResult bucksPays { get; set; }
    public ScatterWins scatterWins { get; set; }
    public JackpotBonusResult jackpotBonus { get; set; }
    public bool isJackpotBonusActive { get; set; }
    public bool isJackpotBonusTriggered { get; set; }
    public bool isFreeSpinActive { get; set; }
    public bool isFreeSpinTriggered { get; set; }
    public int freeSpinCount { get; set; }
    public bool jackpotTriggered { get; set; }
    public double jackpotAmount { get; set; }
    public double inBalance { get; set; }
    public double outBalance { get; set; }
}

[Serializable]
public class BucksPaysResult
{
    public List<StarHit> stars { get; set; }
    public double totalBucksWin { get; set; }
}

/// <summary>One paying star on the grid: matrix[row][col].</summary>
[Serializable]
public class StarHit
{
    public int row { get; set; }
    public int col { get; set; }
    public int symbolId { get; set; }
    public string type { get; set; } // "RED_STAR", "YELLOW_STAR", "GREEN_STAR"
    public double multiplier { get; set; }
    public double valueCash { get; set; }
}

[Serializable]
public class ScatterWins
{
    public int scattersCount { get; set; }
    public List<ScatterHit> scatterHits { get; set; }
    public int totalSpinsAwarded { get; set; }
    public bool jackpotBonusTriggered { get; set; }
}

[Serializable]
public class ScatterHit
{
    public int row { get; set; }
    public int col { get; set; }
    public int symbolId { get; set; }
    public int spinsAwarded { get; set; }
}

/// <summary>
/// Jackpot bonus (free games) state, sent on the trigger spin and with every bonus spin.
/// Reel i, line i and star column i go together: green (mini), yellow (grand), red (major).
/// </summary>
[Serializable]
public class JackpotBonusResult
{
    public bool active { get; set; }
    public int spinsRemaining { get; set; }
    public int totalSpins { get; set; }
    public int spinsWonInRound { get; set; }
    public BonusLine miniLine { get; set; }
    public BonusLine grandLine { get; set; }
    public BonusLine majorLine { get; set; }
    public double totalBonusWinCash { get; set; } // whole bonus so far, not this spin
    public bool isCompleted { get; set; }
    public List<ScatterHit> triggerScatterPositions { get; set; }
    public BonusReel currentBonusReel { get; set; } // missing on the trigger spin

    [JsonIgnore] public BonusLine[] Lines => new[] { miniLine, grandLine, majorLine };
    [JsonIgnore] public int PlayedSpins => totalSpins - spinsRemaining;
    [JsonIgnore] public double CoinWin => Lines.Where(l => l?.coinValues != null).Sum(l => l.coinValues.Sum());
    /// <summary>
    /// Spins added by the +1 spin symbols that landed this spin (each at least 1). spinsWonInRound isn't used for this:
    /// it keeps its count on later spins, so the +N overlay would show after every spin.
    /// </summary>
    [JsonIgnore] public int SpinsAddedThisSpin =>
        currentBonusReel?.Spots.Where(s => s is { IsFreeSpin: true }).Sum(s => Math.Max(s.spinsAdded, 1)) ?? 0;
}

[Serializable]
public class BonusLine
{
    public string color { get; set; }
    public string name { get; set; }
    public int collectedSpots { get; set; }
    public List<double> coinValues { get; set; } // one per collected spot, bottom to top
    public bool jackpotWon { get; set; }
    public double jackpotAmount { get; set; }
    public List<double> multipliers { get; set; }
    public double lineMultiplier { get; set; }
    public double lineTotalWin { get; set; }
}

/// <summary>What landed on each of the 3 bonus reels this spin.</summary>
[Serializable]
public class BonusReel
{
    public BonusSpot spot0_green { get; set; }
    public BonusSpot spot1_yellow { get; set; }
    public BonusSpot spot2_red { get; set; }

    [JsonIgnore] public BonusSpot[] Spots => new[] { spot0_green, spot1_yellow, spot2_red };
}

[Serializable]
public class BonusSpot
{
    internal const string CoinType = "COIN";
    internal const string FreeSpinType = "FREE_SPIN";

    public int symbolId { get; set; }
    public string symbolName { get; set; }
    public bool landed { get; set; }
    public string type { get; set; } // "BLANK", "COIN", "FREE_SPIN"
    public double valueCash { get; set; }
    public int spinsAdded { get; set; }

    [JsonIgnore] public bool IsCoin => landed && type == CoinType;
    [JsonIgnore] public bool IsFreeSpin => landed && type == FreeSpinType;
}
