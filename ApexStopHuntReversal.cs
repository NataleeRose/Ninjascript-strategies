#region Using declarations
using System;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Windows.Media;
using NinjaTrader.Cbi;
using NinjaTrader.Gui;
using NinjaTrader.Gui.Chart;
using NinjaTrader.Gui.Tools;
using NinjaTrader.Data;
using NinjaTrader.NinjaScript;
using NinjaTrader.NinjaScript.Indicators;
using NinjaTrader.NinjaScript.DrawingTools;
#endregion

namespace NinjaTrader.NinjaScript.Strategies
{
    public class ApexStopHuntReversal : Strategy
    {
        private double   cumTPV;
        private double   cumVol;
        private double   vwapValue;
        private DateTime lastVwapDate;

        private double   sessionStartPnL;
        private double   dailyPnL;
        private DateTime lastTradingDay;
        private bool     dailyGoalHit;
        private bool     dailyLimitHit;
        private int      tradesToday;
        private int      winsToday;
        private int      consecLosses;

        private bool     ordersPlaced;
        private bool     breakevenSet;
        private double   entryPrice;
        private bool     inLong;
        private bool     inShort;

        private double   spikeHigh;
        private double   spikeLow;
        private bool     spikeUpDetected;
        private bool     spikeDownDetected;

        private ATR atrInd;
        private EMA volEmaInd;
        private EMA emaFastInd;
        private EMA emaSlowInd;

        #region Parameters

        [NinjaScriptProperty][Range(1.0, 5.0)]
        [Display(Name = "Spike Size (ATR multiplier)", Order = 1, GroupName = "01  Entry Logic")]
        public double SpikeATR { get; set; }

        [NinjaScriptProperty][Range(2, 10)]
        [Display(Name = "Spike Bars", Order = 2, GroupName = "01  Entry Logic")]
        public int SpikeBars { get; set; }

        [NinjaScriptProperty][Range(1.0, 3.0)]
        [Display(Name = "Volume Multiplier", Order = 3, GroupName = "01  Entry Logic")]
        public double VolMult { get; set; }

        [NinjaScriptProperty][Range(5, 30)]
        [Display(Name = "ATR Period", Order = 4, GroupName = "01  Entry Logic")]
        public int AtrPeriod { get; set; }

        [NinjaScriptProperty][Range(5, 50)]
        [Display(Name = "Volume EMA Period", Order = 5, GroupName = "01  Entry Logic")]
        public int VolEmaPeriod { get; set; }

        [NinjaScriptProperty][Range(3, 20)]
        [Display(Name = "EMA Fast", Order = 6, GroupName = "01  Entry Logic")]
        public int EmaFast { get; set; }

        [NinjaScriptProperty][Range(10, 50)]
        [Display(Name = "EMA Slow", Order = 7, GroupName = "01  Entry Logic")]
        public int EmaSlow { get; set; }

        [NinjaScriptProperty]
        [Display(Name = "Allow Longs", Order = 8, GroupName = "01  Entry Logic")]
        public bool AllowLongs { get; set; }

        [NinjaScriptProperty]
        [Display(Name = "Allow Shorts", Order = 9, GroupName = "01  Entry Logic")]
        public bool AllowShorts { get; set; }

        [NinjaScriptProperty][Range(1, 20)]
        [Display(Name = "Contracts", Order = 1, GroupName = "02  Position Sizing")]
        public int Qty { get; set; }

        [NinjaScriptProperty][Range(5, 200)]
        [Display(Name = "Profit Target (ticks)", Order = 2, GroupName = "02  Position Sizing")]
        public int ProfitTicks { get; set; }

        [NinjaScriptProperty][Range(5, 100)]
        [Display(Name = "Stop Loss (ticks)", Order = 3, GroupName = "02  Position Sizing")]
        public int StopTicks { get; set; }

        [NinjaScriptProperty][Range(5, 100)]
        [Display(Name = "Breakeven Trigger (ticks)", Order = 4, GroupName = "02  Position Sizing")]
        public int BETrigger { get; set; }

        [NinjaScriptProperty][Range(5, 100)]
        [Display(Name = "Trail Stop (ticks)", Order = 5, GroupName = "02  Position Sizing")]
        public int TrailTicks { get; set; }

        [NinjaScriptProperty]
        [Display(Name = "Trade Start Time (HH:mm)",
                 Description = "Time to start looking for trades e.g. 09:30",
                 Order = 1, GroupName = "03  Trading Window")]
        public string TradeStart { get; set; }

        [NinjaScriptProperty]
        [Display(Name = "Trade End Time (HH:mm)",
                 Description = "Time to stop taking new trades e.g. 15:00",
                 Order = 2, GroupName = "03  Trading Window")]
        public string TradeEnd { get; set; }

        [NinjaScriptProperty]
        [Display(Name = "Flatten Time (HH:mm)",
                 Description = "Time to force close all positions e.g. 15:45",
                 Order = 3, GroupName = "03  Trading Window")]
        public string FlattenTime { get; set; }

        [NinjaScriptProperty][Range(100, 50000)]
        [Display(Name = "Daily Profit Goal ($)", Order = 1, GroupName = "04  Apex Risk Rules")]
        public double DailyGoal { get; set; }

        [NinjaScriptProperty][Range(100, 50000)]
        [Display(Name = "Daily Loss Limit ($)", Order = 2, GroupName = "04  Apex Risk Rules")]
        public double DailyLimit { get; set; }

        [NinjaScriptProperty][Range(1, 20)]
        [Display(Name = "Max Trades Per Day", Order = 3, GroupName = "04  Apex Risk Rules")]
        public int MaxTrades { get; set; }

        [NinjaScriptProperty][Range(1, 10)]
        [Display(Name = "Max Consecutive Losses", Order = 4, GroupName = "04  Apex Risk Rules")]
        public int MaxConsecLoss { get; set; }

        #endregion

        protected override void OnStateChange()
        {
            if (State == State.SetDefaults)
            {
                Description                  = "Apex Stop Hunt Reversal v9";
                Name                         = "ApexStopHuntReversal";
                Calculate                    = Calculate.OnBarClose;
                EntriesPerDirection          = 1;
                EntryHandling                = EntryHandling.AllEntries;
                IsExitOnSessionCloseStrategy = false;
                IsFillLimitOnTouch           = false;
                TraceOrders                  = false;
                BarsRequiredToTrade          = 30;

                SpikeATR      = 2.0;
                SpikeBars     = 3;
                VolMult       = 1.5;
                AtrPeriod     = 10;
                VolEmaPeriod  = 20;
                EmaFast       = 9;
                EmaSlow       = 21;
                AllowLongs    = true;
                AllowShorts   = true;

                Qty           = 2;
                ProfitTicks   = 25;
                StopTicks     = 10;
                BETrigger     = 10;
                TrailTicks    = 12;

                // ── Adjustable time window ────────────────────────
                TradeStart    = "09:30";
                TradeEnd      = "15:00";
                FlattenTime   = "15:45";

                DailyGoal     = 400;
                DailyLimit    = 500;
                MaxTrades     = 8;
                MaxConsecLoss = 2;
            }
            else if (State == State.Configure)
            {
                atrInd     = ATR(AtrPeriod);
                volEmaInd  = EMA(Volume, VolEmaPeriod);
                emaFastInd = EMA(EmaFast);
                emaSlowInd = EMA(EmaSlow);
            }
        }

        protected override void OnBarUpdate()
        {
            if (CurrentBar < BarsRequiredToTrade) return;

            if (Time[0].Date != lastTradingDay)
            {
                lastTradingDay    = Time[0].Date;
                tradesToday       = 0;
                winsToday         = 0;
                consecLosses      = 0;
                dailyGoalHit      = false;
                dailyLimitHit     = false;
                breakevenSet      = false;
                ordersPlaced      = false;
                inLong            = false;
                inShort           = false;
                spikeUpDetected   = false;
                spikeDownDetected = false;
                spikeHigh         = 0;
                spikeLow          = double.MaxValue;
                sessionStartPnL   = GetPnL();
            }

            UpdateVWAP();
            UpdateDailyPnL();

            TimeSpan ts      = Time[0].TimeOfDay;
            TimeSpan start   = ParseTime(TradeStart);
            TimeSpan end     = ParseTime(TradeEnd);
            TimeSpan flatten = ParseTime(FlattenTime);

            DrawPanel(ts, start, end);

            // EOD flatten
            if (ts >= flatten)
            {
                if (Position.MarketPosition == MarketPosition.Long)  ExitLong("EOD");
                if (Position.MarketPosition == MarketPosition.Short) ExitShort("EOD");
                return;
            }

            // Daily guards
            if (dailyGoalHit || dailyLimitHit)
            {
                if (Position.MarketPosition == MarketPosition.Long)  ExitLong("Guard");
                if (Position.MarketPosition == MarketPosition.Short) ExitShort("Guard");
                return;
            }

            // Always detect spikes
            DetectSpike();

            if (ts < start || ts >= end) return;
            if (NearNews(ts)) return;

            // Breakeven
            if (Position.MarketPosition != MarketPosition.Flat && !breakevenSet)
            {
                double tick = TickSize;
                if (inLong && Close[0] >= entryPrice + BETrigger * tick)
                {
                    SetStopLoss(CalculationMode.Price, entryPrice + tick);
                    SetTrailStop(CalculationMode.Ticks, TrailTicks);
                    breakevenSet = true;
                }
                else if (inShort && Close[0] <= entryPrice - BETrigger * tick)
                {
                    SetStopLoss(CalculationMode.Price, entryPrice - tick);
                    SetTrailStop(CalculationMode.Ticks, TrailTicks);
                    breakevenSet = true;
                }
            }

            // VWAP exit
            if (Position.MarketPosition != MarketPosition.Flat && breakevenSet)
            {
                if (inLong  && Close[0] >= vwapValue) { ExitLong("VWAPTarget");  return; }
                if (inShort && Close[0] <= vwapValue) { ExitShort("VWAPTarget"); return; }
            }

            if (Position.MarketPosition == MarketPosition.Flat)
            {
                inLong       = false;
                inShort      = false;
                ordersPlaced = false;
                breakevenSet = false;

                if (tradesToday  >= MaxTrades)     return;
                if (consecLosses >= MaxConsecLoss) return;

                CheckEntry();
            }
        }

        private void DetectSpike()
        {
            double atr       = atrInd[0];
            double spikeSize = SpikeATR * atr;
            double avgVol    = volEmaInd[0];

            double maxVol = 0;
            for (int i = 0; i < SpikeBars; i++)
                if (Volume[i] > maxVol) maxVol = Volume[i];

            bool highVol = maxVol >= avgVol * VolMult;

            double highestHigh = double.MinValue;
            double lowestLow   = double.MaxValue;
            for (int i = 0; i < SpikeBars; i++)
            {
                if (High[i] > highestHigh) highestHigh = High[i];
                if (Low[i]  < lowestLow)  lowestLow   = Low[i];
            }

            double move = highestHigh - lowestLow;

            bool spikeUp =
                highVol                             &&
                move >= spikeSize                   &&
                Close[0] > Close[SpikeBars]         &&
                Close[0] >= highestHigh - atr * 0.3;

            bool spikeDown =
                highVol                             &&
                move >= spikeSize                   &&
                Close[0] < Close[SpikeBars]         &&
                Close[0] <= lowestLow + atr * 0.3;

            if (spikeUp && !spikeUpDetected)
            {
                spikeUpDetected   = true;
                spikeDownDetected = false;
                spikeHigh         = highestHigh;
                spikeLow          = lowestLow;
                Print($"[SPIKE UP] {Time[0]:HH:mm} Move={move:F2} ATR={atr:F2}");
            }
            else if (spikeDown && !spikeDownDetected)
            {
                spikeDownDetected = true;
                spikeUpDetected   = false;
                spikeHigh         = highestHigh;
                spikeLow          = lowestLow;
                Print($"[SPIKE DOWN] {Time[0]:HH:mm} Move={move:F2} ATR={atr:F2}");
            }
        }

        private void CheckEntry()
        {
            if (!spikeUpDetected && !spikeDownDetected) return;

            bool longSetup =
                AllowLongs                 &&
                spikeDownDetected          &&
                Close[0] > Close[1]        &&
                Low[0]   > Low[1]          &&
                Close[0] < vwapValue       &&
                Close[0] > spikeLow;

            bool shortSetup =
                AllowShorts                &&
                spikeUpDetected            &&
                Close[0] < Close[1]        &&
                High[0]  < High[1]         &&
                Close[0] > vwapValue       &&
                Close[0] < spikeHigh;

            if (longSetup && !ordersPlaced)
            {
                SetProfitTarget(CalculationMode.Ticks, ProfitTicks);
                SetStopLoss(CalculationMode.Ticks, StopTicks);
                EnterLong(Qty, "Long");
                ordersPlaced      = true;
                spikeDownDetected = false;
                Print($"[LONG] {Time[0]:HH:mm} Price={Close[0]:F2} VWAP={vwapValue:F2}");
            }
            else if (shortSetup && !ordersPlaced)
            {
                SetProfitTarget(CalculationMode.Ticks, ProfitTicks);
                SetStopLoss(CalculationMode.Ticks, StopTicks);
                EnterShort(Qty, "Short");
                ordersPlaced    = true;
                spikeUpDetected = false;
                Print($"[SHORT] {Time[0]:HH:mm} Price={Close[0]:F2} VWAP={vwapValue:F2}");
            }
        }

        protected override void OnOrderUpdate(Order order,
            double limitPrice, double stopPrice,
            int quantity, int filled,
            double averageFillPrice, OrderState orderState,
            DateTime time, ErrorCode error, string nativeError)
        {
            if (order.Name == "Long" && orderState == OrderState.Filled)
            { entryPrice = averageFillPrice; inLong = true; inShort = false; }
            else if (order.Name == "Short" && orderState == OrderState.Filled)
            { entryPrice = averageFillPrice; inShort = true; inLong = false; }
        }

        protected override void OnExecutionUpdate(Execution ex,
            string exId, double price, int qty,
            MarketPosition mp, string orderId, DateTime time)
        {
            if (ex.Order?.OrderState != OrderState.Filled) return;
            string n = ex.Order.Name ?? "";
            if (n.Contains("Profit") || n.Contains("Stop")  ||
                n.Contains("VWAP")   || n.Contains("Trail") ||
                n.Contains("Guard")  || n.Contains("EOD"))
            {
                tradesToday++;
                double pnl = SystemPerformance.AllTrades.Count > 0
                    ? SystemPerformance.AllTrades[
                        SystemPerformance.AllTrades.Count - 1].ProfitCurrency
                    : 0;
                if (pnl > 0)      { winsToday++; consecLosses = 0; }
                else if (pnl < 0) { consecLosses++; }
                Print($"[TRADE #{tradesToday}] P&L=${pnl:F2} W:{winsToday} Day=${dailyPnL:F2}");
            }
        }

        private void UpdateVWAP()
        {
            if (Time[0].Date != lastVwapDate)
            { cumTPV = 0; cumVol = 0; lastVwapDate = Time[0].Date; }
            double tp = (High[0] + Low[0] + Close[0]) / 3.0;
            cumTPV += tp * Volume[0];
            cumVol += Volume[0];
            vwapValue = cumVol > 0 ? cumTPV / cumVol : Close[0];
        }

        private void UpdateDailyPnL()
        {
            dailyPnL = GetPnL() - sessionStartPnL;
            if (!dailyGoalHit  && dailyPnL >=  DailyGoal) { dailyGoalHit  = true; Print($"[APEX] Goal! ${dailyPnL:F2}"); }
            if (!dailyLimitHit && dailyPnL <= -DailyLimit) { dailyLimitHit = true; Print($"[APEX] Limit! ${dailyPnL:F2}"); }
        }

        private double GetPnL()
        {
            try { return Account?.Get(AccountItem.RealizedProfitLoss, Currency.UsDollar) ?? 0; }
            catch { return 0; }
        }

        private TimeSpan ParseTime(string s)
        {
            try { return TimeSpan.Parse(s); }
            catch { return TimeSpan.Zero; }
        }

        private bool NearNews(TimeSpan ts)
        {
            TimeSpan[] times = {
                new TimeSpan(8,  30, 0), new TimeSpan(10, 0, 0),
                new TimeSpan(14,  0, 0), new TimeSpan(14, 30, 0)
            };
            foreach (TimeSpan t in times)
                if (Math.Abs((ts - t).TotalMinutes) <= 5) return true;
            return false;
        }

        private void DrawPanel(TimeSpan ts, TimeSpan start, TimeSpan end)
        {
            string pos =
                Position.MarketPosition == MarketPosition.Long  ? "LONG"  :
                Position.MarketPosition == MarketPosition.Short ? "SHORT" : "FLAT";
            string pnlStr =
                dailyGoalHit  ? "GOAL HIT"  :
                dailyLimitHit ? "LIMIT HIT" :
                $"${dailyPnL:F0} / ${DailyGoal}";
            string window = (ts >= start && ts < end) ? "ACTIVE" : "WAITING";
            string spike  =
                spikeUpDetected   ? "SPIKE UP - short watch"  :
                spikeDownDetected ? "SPIKE DOWN - long watch" : "No spike";

            string panel =
                $"ApexStopHuntReversal v9\n" +
                $"Window    : {TradeStart}-{TradeEnd} [{window}]\n" +
                $"Position  : {pos}{(breakevenSet ? " BE" : "")}\n" +
                $"VWAP      : {vwapValue:F2}\n" +
                $"Spike     : {spike}\n" +
                $"Day P&L   : {pnlStr}\n" +
                $"Trades    : {tradesToday}/{MaxTrades} W:{winsToday}\n" +
                $"ConsecLoss: {consecLosses}/{MaxConsecLoss}";

            Draw.TextFixed(this, "Panel", panel,
                TextPosition.BottomLeft, Brushes.White,
                new SimpleFont("Consolas", 9), Brushes.Transparent,
                new SolidColorBrush(Color.FromArgb(190, 15, 15, 25)), 80);
        }
    }
}
