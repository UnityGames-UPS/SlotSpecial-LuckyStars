using System.Linq;
using Newtonsoft.Json;
using NUnit.Framework;

/// <summary>Checks the backend's sample init/result payloads bind to the DTOs in DataClass.cs.</summary>
public class BackendDataParseTests
{
    private const string InitJson = @"{""id"":""initData"",""gameData"":{""lines"":[],""bets"":[0.01,0.02,0.04,0.05,0.07,0.1,0.2,0.4,0.5,0.7,1,1.5,2,3,4,5],""totalLines"":50},""features"":{""bucksPays"":{""enabled"":true,""redStar"":{""values"":[1,1.5,2,3,4],""weights"":[35,25,20,12,8],""maxMultiplier"":4,""minMultiplier"":1},""greenStar"":{""values"":[0.05,0.1,0.2,0.5,1],""weights"":[35,25,20,12,8],""maxMultiplier"":1,""minMultiplier"":0.05},""yellowStar"":{""values"":[5,6,8,10,12,15,20],""weights"":[35,25,15,12,7,4,2],""maxMultiplier"":20,""minMultiplier"":5}},""jackpotBonus"":{""lines"":{""mini"":{""color"":""green"",""coinValues"":[0.2,0.5,1,1.5,2],""spotsCount"":6,""coinWeights"":[35,30,20,10,5],""multipliers"":[2,3,5],""jackpotMultiplier"":20,""multiplierWeights"":[60,30,10]},""grand"":{""color"":""yellow"",""coinValues"":[5,8,10,15,20],""spotsCount"":6,""coinWeights"":[40,25,20,10,5],""multipliers"":[2,3,5,10],""jackpotMultiplier"":2000,""multiplierWeights"":[40,30,20,10]},""major"":{""color"":""red"",""coinValues"":[1,2,3,4,5],""spotsCount"":6,""coinWeights"":[35,30,20,10,5],""multipliers"":[2,3,5,10],""jackpotMultiplier"":500,""multiplierWeights"":[50,30,15,5]}},""enabled"":true,""minScatters"":5,""maxTotalSpins"":75,""scatterSpinsWeights"":{""1"":25,""2"":55,""3"":12,""4"":5,""5"":3},""bonusReelProbabilities"":{""spot3_red"":0.2,""spot1_green"":0.35,""spot2_yellow"":0.25,""spot4_plus1Spin"":0.15}},""jackpots"":{""mini"":20,""grand"":2000,""major"":500,""minor"":100}},""uiData"":{""paylines"":{""symbols"":[{""id"":0,""name"":""Purple Gem"",""multiplier"":[],""description"":""blank""},{""id"":1,""name"":""Red Star"",""multiplier"":[],""description"":""bucks""},{""id"":2,""name"":""Yellow Star"",""multiplier"":[],""description"":""bucks""},{""id"":3,""name"":""Super Stars Scatter"",""multiplier"":[],""description"":""scatter""},{""id"":4,""name"":""Green Star"",""multiplier"":[],""description"":""bonus""}]}},""player"":{""balance"":344172.71},""jackpotData"":{""values"":{""miniJackpot"":""491.82"",""minorJackpot"":""983.65"",""majorJackpot"":""1475.47"",""grandJackpot"":""1967.30""}}}";

    private const string ResultJson = @"{""success"":true,""matrix"":[[""0"",""4"",""0"",""0"",""0""],[""3"",""0"",""3"",""0"",""4""],[""4"",""0"",""0"",""0"",""0""]],""id"":""ResultData"",""player"":{""balance"":344172.54},""payload"":{""betAmountPerLine"":0.01,""totalBetAmount"":0.5,""winAmount"":0.33,""lineWins"":[],""linesWinAmount"":0,""bucksPays"":{""stars"":[{""row"":0,""col"":1,""symbolId"":4,""type"":""GREEN_STAR"",""multiplier"":0.1,""valueCash"":0.05},{""row"":1,""col"":4,""symbolId"":4,""type"":""GREEN_STAR"",""multiplier"":0.5,""valueCash"":0.25},{""row"":2,""col"":0,""symbolId"":4,""type"":""GREEN_STAR"",""multiplier"":0.05,""valueCash"":0.03}],""totalBucksWin"":0.33},""scatterWins"":{""scattersCount"":2,""scatterHits"":[{""row"":1,""col"":0,""symbolId"":3,""spinsAwarded"":0},{""row"":1,""col"":2,""symbolId"":3,""spinsAwarded"":0}],""totalSpinsAwarded"":0,""jackpotBonusTriggered"":false},""isJackpotBonusActive"":false,""isJackpotBonusTriggered"":false,""isFreeSpinActive"":false,""isFreeSpinTriggered"":false,""freeSpinCount"":0,""jackpotTriggered"":false,""jackpotAmount"":0,""inBalance"":344172.71,""outBalance"":344172.54,""grandTotalWin"":0.33,""netReturnRatio"":0.66}}";

    // Trigger spin: 11 scatters start a 23-spin jackpot bonus.
    private const string BonusTriggerJson = @"{""success"":true,""matrix"":[[""3"",""0"",""3"",""3"",""0""],[""2"",""3"",""3"",""3"",""3""],[""3"",""3"",""0"",""3"",""3""]],""id"":""ResultData"",""player"":{""balance"":359524.4},""payload"":{""betAmountPerLine"":0.01,""totalBetAmount"":0.5,""winAmount"":4,""lineWins"":[],""linesWinAmount"":0,""bucksPays"":{""stars"":[{""row"":1,""col"":0,""symbolId"":2,""type"":""YELLOW_STAR"",""multiplier"":8,""valueCash"":4}],""totalBucksWin"":4},""scatterWins"":{""scattersCount"":11,""scatterHits"":[{""row"":0,""col"":0,""symbolId"":3,""spinsAwarded"":4},{""row"":0,""col"":2,""symbolId"":3,""spinsAwarded"":1},{""row"":0,""col"":3,""symbolId"":3,""spinsAwarded"":1},{""row"":1,""col"":1,""symbolId"":3,""spinsAwarded"":1},{""row"":1,""col"":2,""symbolId"":3,""spinsAwarded"":2},{""row"":1,""col"":3,""symbolId"":3,""spinsAwarded"":1},{""row"":1,""col"":4,""symbolId"":3,""spinsAwarded"":2},{""row"":2,""col"":0,""symbolId"":3,""spinsAwarded"":2},{""row"":2,""col"":1,""symbolId"":3,""spinsAwarded"":2},{""row"":2,""col"":3,""symbolId"":3,""spinsAwarded"":2},{""row"":2,""col"":4,""symbolId"":3,""spinsAwarded"":5}],""totalSpinsAwarded"":23,""jackpotBonusTriggered"":true},""jackpotBonus"":{""active"":true,""spinsRemaining"":23,""totalSpins"":23,""spinsWonInRound"":0,""miniLine"":{""color"":""green"",""name"":""Mini Line"",""collectedSpots"":0,""coinValues"":[],""jackpotWon"":false,""jackpotAmount"":10,""multipliers"":[],""lineMultiplier"":1,""lineTotalWin"":0},""grandLine"":{""color"":""yellow"",""name"":""Grand Line"",""collectedSpots"":0,""coinValues"":[],""jackpotWon"":false,""jackpotAmount"":1000,""multipliers"":[],""lineMultiplier"":1,""lineTotalWin"":0},""majorLine"":{""color"":""red"",""name"":""Major Line"",""collectedSpots"":0,""coinValues"":[],""jackpotWon"":false,""jackpotAmount"":250,""multipliers"":[],""lineMultiplier"":1,""lineTotalWin"":0},""totalBonusWinCash"":0,""isCompleted"":false,""triggerScatterPositions"":[{""row"":0,""col"":0,""symbolId"":3,""spinsAwarded"":4},{""row"":0,""col"":2,""symbolId"":3,""spinsAwarded"":1},{""row"":0,""col"":3,""symbolId"":3,""spinsAwarded"":1},{""row"":1,""col"":1,""symbolId"":3,""spinsAwarded"":1},{""row"":1,""col"":2,""symbolId"":3,""spinsAwarded"":2},{""row"":1,""col"":3,""symbolId"":3,""spinsAwarded"":1},{""row"":1,""col"":4,""symbolId"":3,""spinsAwarded"":2},{""row"":2,""col"":0,""symbolId"":3,""spinsAwarded"":2},{""row"":2,""col"":1,""symbolId"":3,""spinsAwarded"":2},{""row"":2,""col"":3,""symbolId"":3,""spinsAwarded"":2},{""row"":2,""col"":4,""symbolId"":3,""spinsAwarded"":5}]},""isJackpotBonusActive"":true,""isJackpotBonusTriggered"":true,""isFreeSpinActive"":true,""isFreeSpinTriggered"":true,""freeSpinCount"":23,""jackpotTriggered"":false,""jackpotAmount"":0,""inBalance"":359520.9,""outBalance"":359524.4,""grandTotalWin"":4,""netReturnRatio"":8}}";

    // Bonus spin where a green coin (0.75) and a +1 spin land.
    private const string BonusCoinSpinJson = @"{""success"":true,""matrix"":[[""4"",""0"",""3""]],""id"":""ResultData"",""player"":{""balance"":359523.9},""payload"":{""betAmountPerLine"":0,""totalBetAmount"":0,""winAmount"":0.75,""lineWins"":[],""linesWinAmount"":0,""bucksPays"":{""stars"":[],""totalBucksWin"":0},""jackpotBonus"":{""active"":true,""spinsRemaining"":28,""totalSpins"":29,""spinsWonInRound"":1,""miniLine"":{""color"":""green"",""name"":""Mini Line"",""collectedSpots"":1,""coinValues"":[0.75],""jackpotWon"":false,""jackpotAmount"":10,""multipliers"":[],""lineMultiplier"":1,""lineTotalWin"":0.75},""grandLine"":{""color"":""yellow"",""name"":""Grand Line"",""collectedSpots"":0,""coinValues"":[],""jackpotWon"":false,""jackpotAmount"":1000,""multipliers"":[],""lineMultiplier"":1,""lineTotalWin"":0},""majorLine"":{""color"":""red"",""name"":""Major Line"",""collectedSpots"":0,""coinValues"":[],""jackpotWon"":false,""jackpotAmount"":250,""multipliers"":[],""lineMultiplier"":1,""lineTotalWin"":0},""totalBonusWinCash"":0.75,""isCompleted"":false,""triggerScatterPositions"":[{""row"":0,""col"":0,""symbolId"":3,""spinsAwarded"":1},{""row"":0,""col"":2,""symbolId"":3,""spinsAwarded"":2},{""row"":0,""col"":3,""symbolId"":3,""spinsAwarded"":2},{""row"":0,""col"":4,""symbolId"":3,""spinsAwarded"":3},{""row"":1,""col"":1,""symbolId"":3,""spinsAwarded"":2},{""row"":1,""col"":2,""symbolId"":3,""spinsAwarded"":5},{""row"":1,""col"":3,""symbolId"":3,""spinsAwarded"":4},{""row"":1,""col"":4,""symbolId"":3,""spinsAwarded"":1},{""row"":2,""col"":0,""symbolId"":3,""spinsAwarded"":2},{""row"":2,""col"":1,""symbolId"":3,""spinsAwarded"":2},{""row"":2,""col"":2,""symbolId"":3,""spinsAwarded"":1},{""row"":2,""col"":3,""symbolId"":3,""spinsAwarded"":2},{""row"":2,""col"":4,""symbolId"":3,""spinsAwarded"":1}],""currentBonusReel"":{""spot0_green"":{""symbolId"":4,""symbolName"":""Green Star"",""landed"":true,""type"":""COIN"",""valueCash"":0.75},""spot1_yellow"":{""symbolId"":0,""symbolName"":""Purple Gem"",""landed"":false,""type"":""BLANK""},""spot2_red"":{""symbolId"":3,""symbolName"":""Super Stars"",""landed"":true,""type"":""FREE_SPIN"",""spinsAdded"":1}},""matrix"":[[""4"",""0"",""3""]]},""isJackpotBonusActive"":true,""isJackpotBonusTriggered"":false,""isFreeSpinActive"":true,""isFreeSpinTriggered"":false,""freeSpinCount"":28,""jackpotTriggered"":false,""jackpotAmount"":0,""inBalance"":359523.9,""outBalance"":359523.9,""grandTotalWin"":0,""netReturnRatio"":0}}";

    // Second bonus spin of the 6-spin round: a coin adds to the green line, totalBonusWinCash runs on.
    private const string BonusSecondCoinJson = @"{""success"":true,""matrix"":[[""4"",""0"",""0""]],""id"":""ResultData"",""player"":{""balance"":359526.36},""payload"":{""betAmountPerLine"":0,""totalBetAmount"":0,""winAmount"":0.1,""lineWins"":[],""linesWinAmount"":0,""bucksPays"":{""stars"":[],""totalBucksWin"":0},""jackpotBonus"":{""active"":true,""spinsRemaining"":4,""totalSpins"":6,""spinsWonInRound"":0,""miniLine"":{""color"":""green"",""name"":""Mini Line"",""collectedSpots"":2,""coinValues"":[0.25,0.1],""jackpotWon"":false,""jackpotAmount"":10,""multipliers"":[],""lineMultiplier"":1,""lineTotalWin"":0.35},""grandLine"":{""color"":""yellow"",""name"":""Grand Line"",""collectedSpots"":0,""coinValues"":[],""jackpotWon"":false,""jackpotAmount"":1000,""multipliers"":[],""lineMultiplier"":1,""lineTotalWin"":0},""majorLine"":{""color"":""red"",""name"":""Major Line"",""collectedSpots"":0,""coinValues"":[],""jackpotWon"":false,""jackpotAmount"":250,""multipliers"":[],""lineMultiplier"":1,""lineTotalWin"":0},""totalBonusWinCash"":0.35,""isCompleted"":false,""triggerScatterPositions"":[{""row"":1,""col"":0,""symbolId"":3,""spinsAwarded"":1},{""row"":1,""col"":1,""symbolId"":3,""spinsAwarded"":1},{""row"":1,""col"":2,""symbolId"":3,""spinsAwarded"":1},{""row"":1,""col"":3,""symbolId"":3,""spinsAwarded"":1},{""row"":2,""col"":1,""symbolId"":3,""spinsAwarded"":1},{""row"":2,""col"":4,""symbolId"":3,""spinsAwarded"":1}],""currentBonusReel"":{""spot0_green"":{""symbolId"":4,""symbolName"":""Green Star"",""landed"":true,""type"":""COIN"",""valueCash"":0.1},""spot1_yellow"":{""symbolId"":0,""symbolName"":""Purple Gem"",""landed"":false,""type"":""BLANK""},""spot2_red"":{""symbolId"":0,""symbolName"":""Purple Gem"",""landed"":false,""type"":""BLANK""}},""matrix"":[[""4"",""0"",""0""]]},""isJackpotBonusActive"":true,""isJackpotBonusTriggered"":false,""isFreeSpinActive"":true,""isFreeSpinTriggered"":false,""freeSpinCount"":4,""jackpotTriggered"":false,""jackpotAmount"":0,""inBalance"":359526.36,""outBalance"":359526.36,""grandTotalWin"":0,""netReturnRatio"":0}}";

    [Test]
    public void InitData_BindsBetsBucksPaysAndJackpots()
    {
        Root init = JsonConvert.DeserializeObject<Root>(InitJson);

        Assert.AreEqual("initData", init.id);
        Assert.AreEqual(50, init.gameData.totalLines);
        Assert.AreEqual(16, init.gameData.bets.Count);
        Assert.AreEqual(0.05, init.features.bucksPays.greenStar.minMultiplier, 1e-9);
        Assert.AreEqual(4, init.features.bucksPays.redStar.maxMultiplier, 1e-9);
        Assert.AreEqual(20, init.features.bucksPays.yellowStar.maxMultiplier, 1e-9);
        Assert.AreEqual(5, init.uiData.paylines.symbols.Count);
        Assert.AreEqual("1967.30", init.jackpotData.values.grandJackpot);
    }

    [Test]
    public void ResultData_BindsMatrixStarsAndScatters()
    {
        Root result = JsonConvert.DeserializeObject<Root>(ResultJson);
        Payload payload = result.payload;

        Assert.AreEqual("ResultData", result.id);
        Assert.AreEqual(3, result.matrix.Count);
        Assert.AreEqual(5, result.matrix[0].Count);
        Assert.AreEqual(0.33, payload.winAmount, 1e-9);
        Assert.AreEqual(0.33, payload.bucksPays.totalBucksWin, 1e-9);
        Assert.AreEqual(3, payload.bucksPays.stars.Count);
        Assert.IsTrue(payload.bucksPays.stars.All(s => s.symbolId == 4 && s.type == "GREEN_STAR"));
        Assert.AreEqual(0, payload.bucksPays.stars[0].row);
        Assert.AreEqual(1, payload.bucksPays.stars[0].col);
        Assert.AreEqual(0.05, payload.bucksPays.stars[0].valueCash, 1e-9);
        // Each star sits on its own symbol in the matrix: matrix[row][col].
        Assert.IsTrue(payload.bucksPays.stars.All(s => result.matrix[s.row][s.col] == s.symbolId.ToString()));
        Assert.AreEqual(2, payload.scatterWins.scattersCount);
        Assert.IsFalse(payload.isJackpotBonusTriggered);
        Assert.AreEqual(344172.54, result.player.balance, 1e-6);
    }

    [Test]
    public void BonusTrigger_BindsJackpotBonusState()
    {
        Payload payload = JsonConvert.DeserializeObject<Root>(BonusTriggerJson).payload;
        JackpotBonusResult bonus = payload.jackpotBonus;

        Assert.IsTrue(payload.isJackpotBonusTriggered);
        Assert.AreEqual(23, bonus.totalSpins);
        Assert.AreEqual(0, bonus.PlayedSpins);
        Assert.AreEqual(11, bonus.triggerScatterPositions.Count);
        Assert.IsNull(bonus.currentBonusReel);
        // Lines come in reel/column order: green, yellow, red.
        CollectionAssert.AreEqual(new[] { "green", "yellow", "red" }, bonus.Lines.Select(l => l.color).ToArray());
        CollectionAssert.AreEqual(new[] { 10.0, 1000.0, 250.0 }, bonus.Lines.Select(l => l.jackpotAmount).ToArray());
        Assert.AreEqual(0, bonus.CoinWin, 1e-9);
    }

    [Test]
    public void BonusSpin_BindsLandedCoinAndExtraSpin()
    {
        JackpotBonusResult bonus = JsonConvert.DeserializeObject<Root>(BonusCoinSpinJson).payload.jackpotBonus;
        BonusSpot[] spots = bonus.currentBonusReel.Spots;

        Assert.IsTrue(spots[0].IsCoin);
        Assert.AreEqual(0.75, spots[0].valueCash, 1e-9);
        Assert.IsFalse(spots[1].IsCoin || spots[1].IsFreeSpin);
        Assert.IsTrue(spots[2].IsFreeSpin);
        Assert.AreEqual(1, spots[2].spinsAdded);
        Assert.AreEqual(1, bonus.spinsWonInRound);
        Assert.AreEqual(1, bonus.SpinsAddedThisSpin);
        Assert.AreEqual(1, bonus.Lines[0].collectedSpots);
        Assert.AreEqual(1, bonus.PlayedSpins);
        Assert.AreEqual(0.75, bonus.CoinWin, 1e-9);
        Assert.AreEqual(0.75, bonus.totalBonusWinCash, 1e-9);
    }

    [Test]
    public void BonusSecondSpin_AccumulatesLineCoins()
    {
        JackpotBonusResult bonus = JsonConvert.DeserializeObject<Root>(BonusSecondCoinJson).payload.jackpotBonus;

        Assert.AreEqual(2, bonus.Lines[0].collectedSpots);
        CollectionAssert.AreEqual(new[] { 0.25, 0.1 }, bonus.Lines[0].coinValues);
        Assert.AreEqual(0, bonus.SpinsAddedThisSpin, "no +1 spin landed, so no +N overlay");
        Assert.AreEqual(0.1, bonus.currentBonusReel.Spots[0].valueCash, 1e-9);
        Assert.AreEqual(2, bonus.PlayedSpins);
        Assert.AreEqual(0.35, bonus.CoinWin, 1e-9);
        Assert.AreEqual(0.35, bonus.totalBonusWinCash, 1e-9);
    }

    // Popup stars: (colour, x offset) in arrival order; colours 0 green, 1 yellow, 2 red.
    [Test]
    public void StarLayout_AllThree_SidesFirstThenCentre()
    {
        CollectionAssert.AreEqual(new[] { (0, -420f), (2, 420f), (1, 0f) },
            TotalWinPopup.StarLayout(new[] { true, true, true }, 420f));
    }

    [Test]
    public void StarLayout_Two_SplitAroundCentreInColourOrder()
    {
        CollectionAssert.AreEqual(new[] { (1, -210f), (2, 210f) }, TotalWinPopup.StarLayout(new[] { false, true, true }, 420f));
        CollectionAssert.AreEqual(new[] { (0, -210f), (2, 210f) }, TotalWinPopup.StarLayout(new[] { true, false, true }, 420f));
    }

    [Test]
    public void StarLayout_One_StaysInCentre()
    {
        CollectionAssert.AreEqual(new[] { (0, 0f) }, TotalWinPopup.StarLayout(new[] { true, false, false }, 420f));
    }
}
