#region Using declarations
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Xml.Serialization;
using NinjaTrader.Cbi;
using NinjaTrader.Gui;
using NinjaTrader.Gui.Chart;
using NinjaTrader.Gui.SuperDom;
using NinjaTrader.Gui.Tools;
using NinjaTrader.Data;
using NinjaTrader.NinjaScript;
using NinjaTrader.Core.FloatingPoint;
using NinjaTrader.NinjaScript.Indicators;
using NinjaTrader.NinjaScript.DrawingTools;
#endregion

// This namespace holds Strategies in this folder and is required. Do not change it.
namespace NinjaTrader.NinjaScript.Strategies.Shelved
{
	public class ApexOrb : Strategy
	{
		// --- session state ---
		private double		orbHigh;
		private double		orbLow;
		private bool		rangeStarted;
		private bool		rangeComplete;
		private bool		rangeTooBig;
		private int			tradesToday;

		protected override void OnStateChange()
		{
			if (State == State.SetDefaults)
			{
				Description									= @"Opening Range Breakout. Builds a high/low range over a defined time window, then trades the first break of that range. Optional filter skips days whose opening range is wider than a set size.";
				Name										= "ApexOrb";
				Calculate									= Calculate.OnBarClose;
				EntriesPerDirection							= 1;
				EntryHandling								= EntryHandling.AllEntries;
				IsExitOnSessionCloseStrategy				= true;
				ExitOnSessionCloseSeconds					= 30;
				IsFillLimitOnTouch							= false;
				MaximumBarsLookBack							= MaximumBarsLookBack.TwoHundredFiftySix;
				OrderFillResolution							= OrderFillResolution.Standard;
				Slippage									= 0;
				StartBehavior								= StartBehavior.WaitUntilFlat;
				TimeInForce									= TimeInForce.Gtc;
				TraceOrders									= false;
				RealtimeErrorHandling						= RealtimeErrorHandling.StopCancelClose;
				StopTargetHandling							= StopTargetHandling.PerEntryExecution;
				BarsRequiredToTrade							= 20;
				IsInstantiatedOnEachOptimizationIteration	= true;

				// --- user parameters ---
				RangeStartTime		= 93000;	// HHmmss, exclusive
				RangeEndTime		= 94500;	// HHmmss, inclusive
				LastEntryTime		= 150000;	// no new entries after this
				UseMaxRangeFilter	= false;	// skip days with an oversized opening range
				MaxRangeTicks		= 600;		// max allowed range width in ticks (600 ticks = 150 MNQ points)
				Quantity			= 1;
				BreakoutBufferTicks	= 2;
				MaxTradesPerDay		= 1;
				AllowLong			= true;
				AllowShort			= true;
				UseRangeStop		= false;	// true = stop at opposite side of range
				StopLossTicks		= 75;		// used only if UseRangeStop = false
				UseFixedTarget		= true;		// false = target is range width x TargetRangeMultiple
				ProfitTargetTicks	= 150;		// used only if UseFixedTarget = true
				TargetRangeMultiple	= 1.0;		// target = range width x this (used only if UseFixedTarget = false)
				ShowDebug			= false;
			}
			else if (State == State.Configure)
			{
			}
			else if (State == State.DataLoaded)
			{
				if (BarsPeriod.BarsPeriodType != BarsPeriodType.Minute
					&& BarsPeriod.BarsPeriodType != BarsPeriodType.Second)
					Print("ApexOrb WARNING: designed for time-based (minute/second) bars. "
						+ "Current type: " + BarsPeriod.BarsPeriodType);
			}
		}

		protected override void OnBarUpdate()
		{
			if (CurrentBar < BarsRequiredToTrade)
				return;

			// --- reset at each new session (handles overnight futures sessions) ---
			if (Bars.IsFirstBarOfSession || CurrentBar == BarsRequiredToTrade)
			{
				orbHigh			= double.MinValue;
				orbLow			= double.MaxValue;
				rangeStarted	= false;
				rangeComplete	= false;
				rangeTooBig		= false;
				tradesToday		= 0;
			}

			int t = ToTime(Time[0]);

			// --- build the opening range ---
			// NT stamps bars at their CLOSE, so a 5-min bar stamped 09:35 covers 09:30-09:35.
			if (t > RangeStartTime && t <= RangeEndTime)
			{
				orbHigh			= rangeStarted ? Math.Max(orbHigh, High[0]) : High[0];
				orbLow			= rangeStarted ? Math.Min(orbLow,  Low[0])  : Low[0];
				rangeStarted	= true;

				if (ShowDebug)
					Print(Time[0] + "  building range  H=" + orbHigh + "  L=" + orbLow);

				return;	// never trade a bar that is still part of the range
			}

			// --- close the range out the first bar after the window ---
			if (rangeStarted && !rangeComplete && t > RangeEndTime)
			{
				rangeComplete = true;

				double widthTicks = (orbHigh - orbLow) / TickSize;

				// --- max range size filter: decided once per day when the range closes ---
				if (UseMaxRangeFilter && widthTicks > MaxRangeTicks)
					rangeTooBig = true;

				if (ShowDebug)
					Print(Time[0] + "  RANGE SET  H=" + orbHigh + "  L=" + orbLow
						+ "  width=" + widthTicks + " ticks"
						+ (rangeTooBig ? "  >> SKIPPED (range larger than " + MaxRangeTicks + " ticks)" : ""));
			}

			// --- entry gates ---
			if (!rangeComplete)						return;
			if (rangeTooBig)						return;
			if (t > LastEntryTime)					return;
			if (tradesToday >= MaxTradesPerDay)		return;
			if (Position.MarketPosition != MarketPosition.Flat) return;

			double buffer		= BreakoutBufferTicks * TickSize;
			double rangeSize	= orbHigh - orbLow;
			if (rangeSize <= 0)						return;

			// --- long breakout ---
			if (AllowLong && Close[0] > orbHigh + buffer)
			{
				if (UseRangeStop)
					SetStopLoss(CalculationMode.Price, orbLow);
				else
					SetStopLoss(CalculationMode.Ticks, StopLossTicks);

				if (UseFixedTarget)
					SetProfitTarget(CalculationMode.Ticks, ProfitTargetTicks);
				else
					SetProfitTarget(CalculationMode.Price, orbHigh + rangeSize * TargetRangeMultiple);

				EnterLong(Quantity, "ORB_Long");
				tradesToday++;

				if (ShowDebug)
					Print(Time[0] + "  LONG breakout @ " + Close[0]);
				return;
			}

			// --- short breakout ---
			if (AllowShort && Close[0] < orbLow - buffer)
			{
				if (UseRangeStop)
					SetStopLoss(CalculationMode.Price, orbHigh);
				else
					SetStopLoss(CalculationMode.Ticks, StopLossTicks);

				if (UseFixedTarget)
					SetProfitTarget(CalculationMode.Ticks, ProfitTargetTicks);
				else
					SetProfitTarget(CalculationMode.Price, orbLow - rangeSize * TargetRangeMultiple);

				EnterShort(Quantity, "ORB_Short");
				tradesToday++;

				if (ShowDebug)
					Print(Time[0] + "  SHORT breakout @ " + Close[0]);
			}
		}

		#region Properties
		[NinjaScriptProperty]
		[Range(0, 235959)]
		[Display(Name = "Range start time (HHmmss)", Order = 1, GroupName = "1. Opening Range")]
		public int RangeStartTime { get; set; }

		[NinjaScriptProperty]
		[Range(0, 235959)]
		[Display(Name = "Range end time (HHmmss)", Order = 2, GroupName = "1. Opening Range")]
		public int RangeEndTime { get; set; }

		[NinjaScriptProperty]
		[Range(0, 235959)]
		[Display(Name = "Last entry time (HHmmss)", Order = 3, GroupName = "1. Opening Range")]
		public int LastEntryTime { get; set; }

		[NinjaScriptProperty]
		[Display(Name = "Use max range size filter", Order = 4, GroupName = "1. Opening Range")]
		public bool UseMaxRangeFilter { get; set; }

		[NinjaScriptProperty]
		[Range(1, int.MaxValue)]
		[Display(Name = "Max range size (ticks)", Order = 5, GroupName = "1. Opening Range")]
		public int MaxRangeTicks { get; set; }

		[NinjaScriptProperty]
		[Range(1, int.MaxValue)]
		[Display(Name = "Quantity", Order = 1, GroupName = "2. Entries")]
		public int Quantity { get; set; }

		[NinjaScriptProperty]
		[Range(0, int.MaxValue)]
		[Display(Name = "Breakout buffer (ticks)", Order = 2, GroupName = "2. Entries")]
		public int BreakoutBufferTicks { get; set; }

		[NinjaScriptProperty]
		[Range(1, int.MaxValue)]
		[Display(Name = "Max trades per day", Order = 3, GroupName = "2. Entries")]
		public int MaxTradesPerDay { get; set; }

		[NinjaScriptProperty]
		[Display(Name = "Allow long", Order = 4, GroupName = "2. Entries")]
		public bool AllowLong { get; set; }

		[NinjaScriptProperty]
		[Display(Name = "Allow short", Order = 5, GroupName = "2. Entries")]
		public bool AllowShort { get; set; }

		[NinjaScriptProperty]
		[Display(Name = "Use opposite range side as stop", Order = 1, GroupName = "3. Exits")]
		public bool UseRangeStop { get; set; }

		[NinjaScriptProperty]
		[Range(1, int.MaxValue)]
		[Display(Name = "Stop loss (ticks)", Order = 2, GroupName = "3. Exits")]
		public int StopLossTicks { get; set; }

		[NinjaScriptProperty]
		[Display(Name = "Use fixed target", Order = 3, GroupName = "3. Exits")]
		public bool UseFixedTarget { get; set; }

		[NinjaScriptProperty]
		[Range(1, int.MaxValue)]
		[Display(Name = "Profit target (ticks)", Order = 4, GroupName = "3. Exits")]
		public int ProfitTargetTicks { get; set; }

		[NinjaScriptProperty]
		[Range(0.1, 10.0)]
		[Display(Name = "Target as range multiple", Order = 5, GroupName = "3. Exits")]
		public double TargetRangeMultiple { get; set; }

		[NinjaScriptProperty]
		[Display(Name = "Print debug to Output window", Order = 1, GroupName = "4. Debug")]
		public bool ShowDebug { get; set; }
		#endregion
	}
}
