# Ninjascript-strategies

NinjaScript trading strategies and indicators for NinjaTrader 8, written in C#.

## Available for custom NinjaScript development

I build NinjaTrader 8 strategies and indicators in NinjaScript (C#). I'm also a futures trader on NQ/MNQ since 2023, so I build strategies I'd trade myself.

**What I can do:**
- Turn your trading rules into a working NT8 strategy
- Backtests with realistic commissions and slippage, using in-sample and out-of-sample splits
- Risk controls: stops, targets, time cutoffs, daily loss limits
- Readable source code and documentation, running in Sim

**Example:** [`ApexORB.cs`](ApexORB.cs) is an opening-range breakout. It builds a 9:30-9:45 AM range, takes the first breakout of it (one trade per day, no entries after 3:00 PM), and exits with a fixed target and stop (default 150-tick target, 75-tick stop). Every setting is adjustable, including using the opposite side of the range as the stop.

## Results: ApexORB backtest

NinjaTrader 8 Strategy Analyzer backtest, Dec 9, 2024 to Dec 9, 2026, MNQ 1-minute bars, 1 contract, with commission and 1 tick of slippage included.

| | |
|---|---|
| Total net profit | $2,441.00 |
| Profit factor | 1.06 |
| Trades | 375 (all long) |
| Win rate | 55.73% |
| Max drawdown | $5,771.10 |
| Average trade | $6.51 |
| Commission paid | $712.50 |

**Settings:** 9:30 to 9:45 AM opening range, 2-tick breakout buffer, one trade per day, no entries after 3:00 PM, stop at the opposite side of the range, target equal to the range size, long only.

**Please note:**
- It was long only.
- These settings differ from the chart below.

![ApexORB example trade](apexorb_chart.png)

*Example trade on MNQ, Dec 9, 2026, using different settings (fixed 150-tick target and 75-tick stop).*

I don't promise profits. I build and test strategies honestly.

**How it works:** Send me your idea and I'll tell you honestly whether it's testable and what it would take. Projects are scoped and quoted up front.

**Contact:** codedbynatalee@gmail.com

*I don't promise profits. I build and test strategies honestly.*
