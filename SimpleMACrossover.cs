// SimpleMACrossover.cs - Moving Average Crossover Indicator with Signals
// Generates BUY signals when fast MA crosses above slow MA
// Generates SELL signals when fast MA crosses below slow MA

using System;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Windows.Media;
using NinjaTrader.Cbi;
using NinjaTrader.Gui;
using NinjaTrader.Gui.Chart;
using NinjaTrader.Data;
using NinjaTrader.NinjaScript;
using NinjaTrader.NinjaScript.DrawingTools;

namespace NinjaTrader.NinjaScript.Indicators
{
    public class SimpleMACrossover : Indicator
    {
        // Private variables
        private Series<double> fastMASeries;
        private Series<double> slowMASeries;
        private int signalCount = 0;

        #region Properties

        [NinjaScriptProperty]
        [Range(1, int.MaxValue)]
        [Display(Name = "Fast MA Period", Description = "Period for the fast moving average", Order = 1, GroupName = "Parameters")]
        public int FastPeriod { get; set; }

        [NinjaScriptProperty]
        [Range(1, int.MaxValue)]
        [Display(Name = "Slow MA Period", Description = "Period for the slow moving average", Order = 2, GroupName = "Parameters")]
        public int SlowPeriod { get; set; }

        [NinjaScriptProperty]
        [Display(Name = "MA Type", Description = "Type of moving average to use", Order = 3, GroupName = "Parameters")]
        public MAType MovingAverageType { get; set; }

        [NinjaScriptProperty]
        [Display(Name = "Show Arrows", Description = "Display arrows at crossover points", Order = 4, GroupName = "Signals")]
        public bool ShowArrows { get; set; }

        [NinjaScriptProperty]
        [Display(Name = "Show Text Labels", Description = "Display BUY/SELL text at crossover points", Order = 5, GroupName = "Signals")]
        public bool ShowTextLabels { get; set; }

        [NinjaScriptProperty]
        [Display(Name = "Enable Alerts", Description = "Enable sound alerts on crossover", Order = 6, GroupName = "Signals")]
        public bool EnableAlerts { get; set; }

        [NinjaScriptProperty]
        [Display(Name = "Arrow Offset (Ticks)", Description = "Distance of arrows from price in ticks", Order = 7, GroupName = "Signals")]
        public int ArrowOffset { get; set; }

        [Browsable(false)]
        [XmlIgnore]
        public Series<double> FastMA
        {
            get { return Values[0]; }
        }

        [Browsable(false)]
        [XmlIgnore]
        public Series<double> SlowMA
        {
            get { return Values[1]; }
        }

        [Browsable(false)]
        [XmlIgnore]
        public Series<double> Signal
        {
            get { return Values[2]; }
        }

        #endregion

        protected override void OnStateChange()
        {
            if (State == State.SetDefaults)
            {
                Description = @"Simple Moving Average Crossover indicator with buy/sell signals";
                Name = "Simple MA Crossover";
                Calculate = Calculate.OnBarClose;
                IsOverlay = true;
                DisplayInDataBox = true;
                DrawOnPricePanel = true;
                ScaleJustification = ScaleJustification.Same;
                IsSuspendedWhileInactive = true;

                // Default parameters
                FastPeriod = 9;
                SlowPeriod = 21;
                MovingAverageType = MAType.SMA;
                ShowArrows = true;
                ShowTextLabels = true;
                EnableAlerts = true;
                ArrowOffset = 10;

                // Add plots for the MAs
                AddPlot(new Stroke(Brushes.DodgerBlue, 2), PlotStyle.Line, "Fast MA");
                AddPlot(new Stroke(Brushes.Orange, 2), PlotStyle.Line, "Slow MA");
                AddPlot(Brushes.Transparent, "Signal"); // Hidden plot for signal values (1=Buy, -1=Sell, 0=None)
            }
            else if (State == State.Configure)
            {
                // Validate parameters
                if (FastPeriod >= SlowPeriod)
                {
                    Print("Warning: Fast MA period should be less than Slow MA period for meaningful signals");
                }
            }
            else if (State == State.DataLoaded)
            {
                fastMASeries = new Series<double>(this);
                slowMASeries = new Series<double>(this);
            }
        }

        protected override void OnBarUpdate()
        {
            // Need enough bars for the slow MA calculation
            if (CurrentBar < SlowPeriod)
                return;

            // Calculate moving averages based on selected type
            double fastMAValue = CalculateMA(FastPeriod);
            double slowMAValue = CalculateMA(SlowPeriod);

            // Store values
            fastMASeries[0] = fastMAValue;
            slowMASeries[0] = slowMAValue;

            // Set plot values
            Values[0][0] = fastMAValue;  // Fast MA
            Values[1][0] = slowMAValue;  // Slow MA
            Values[2][0] = 0;            // Signal (default no signal)

            // Need at least 2 bars to detect crossover
            if (CurrentBar < SlowPeriod + 1)
                return;

            // Detect crossovers
            bool bullishCross = CrossAbove(fastMASeries, slowMASeries, 1);
            bool bearishCross = CrossBelow(fastMASeries, slowMASeries, 1);

            // Generate BUY signal (Fast MA crosses above Slow MA)
            if (bullishCross)
            {
                Values[2][0] = 1; // Buy signal
                signalCount++;

                if (ShowArrows)
                {
                    Draw.ArrowUp(this, "BuyArrow" + CurrentBar, true, 0,
                        Low[0] - (ArrowOffset * TickSize), Brushes.LimeGreen);
                }

                if (ShowTextLabels)
                {
                    Draw.Text(this, "BuyText" + CurrentBar, "BUY", 0,
                        Low[0] - (ArrowOffset + 5) * TickSize, Brushes.LimeGreen);
                }

                if (EnableAlerts && State == State.Realtime)
                {
                    Alert("BuySignal" + signalCount, Priority.High,
                        $"BUY Signal: {Instrument.FullName} - Fast MA crossed above Slow MA",
                        NinjaTrader.Core.Globals.InstallDir + @"\sounds\Alert1.wav",
                        10, Brushes.Green, Brushes.White);
                }

                Print($"[{Time[0]}] BUY Signal: Fast MA ({fastMAValue:F2}) crossed above Slow MA ({slowMAValue:F2})");
            }

            // Generate SELL signal (Fast MA crosses below Slow MA)
            if (bearishCross)
            {
                Values[2][0] = -1; // Sell signal
                signalCount++;

                if (ShowArrows)
                {
                    Draw.ArrowDown(this, "SellArrow" + CurrentBar, true, 0,
                        High[0] + (ArrowOffset * TickSize), Brushes.Red);
                }

                if (ShowTextLabels)
                {
                    Draw.Text(this, "SellText" + CurrentBar, "SELL", 0,
                        High[0] + (ArrowOffset + 5) * TickSize, Brushes.Red);
                }

                if (EnableAlerts && State == State.Realtime)
                {
                    Alert("SellSignal" + signalCount, Priority.High,
                        $"SELL Signal: {Instrument.FullName} - Fast MA crossed below Slow MA",
                        NinjaTrader.Core.Globals.InstallDir + @"\sounds\Alert2.wav",
                        10, Brushes.Red, Brushes.White);
                }

                Print($"[{Time[0]}] SELL Signal: Fast MA ({fastMAValue:F2}) crossed below Slow MA ({slowMAValue:F2})");
            }
        }

        private double CalculateMA(int period)
        {
            switch (MovingAverageType)
            {
                case MAType.SMA:
                    return SMA(period)[0];

                case MAType.EMA:
                    return EMA(period)[0];

                case MAType.WMA:
                    return WMA(period)[0];

                case MAType.HMA:
                    return HMA(period)[0];

                case MAType.TEMA:
                    return TEMA(period)[0];

                case MAType.DEMA:
                    return DEMA(period)[0];

                default:
                    return SMA(period)[0];
            }
        }
    }

    // Enum for MA types
    public enum MAType
    {
        SMA,    // Simple Moving Average
        EMA,    // Exponential Moving Average
        WMA,    // Weighted Moving Average
        HMA,    // Hull Moving Average
        TEMA,   // Triple Exponential Moving Average
        DEMA    // Double Exponential Moving Average
    }
}

#region NinjaScript generated code. Neither change nor remove.

namespace NinjaTrader.NinjaScript.Indicators
{
    public partial class Indicator : NinjaTrader.Gui.NinjaScript.IndicatorRenderBase
    {
        private SimpleMACrossover[] cacheSimpleMACrossover;
        public SimpleMACrossover SimpleMACrossover(int fastPeriod, int slowPeriod, MAType movingAverageType, bool showArrows, bool showTextLabels, bool enableAlerts, int arrowOffset)
        {
            return SimpleMACrossover(Input, fastPeriod, slowPeriod, movingAverageType, showArrows, showTextLabels, enableAlerts, arrowOffset);
        }

        public SimpleMACrossover SimpleMACrossover(ISeries<double> input, int fastPeriod, int slowPeriod, MAType movingAverageType, bool showArrows, bool showTextLabels, bool enableAlerts, int arrowOffset)
        {
            if (cacheSimpleMACrossover != null)
                for (int idx = 0; idx < cacheSimpleMACrossover.Length; idx++)
                    if (cacheSimpleMACrossover[idx] != null && cacheSimpleMACrossover[idx].FastPeriod == fastPeriod && cacheSimpleMACrossover[idx].SlowPeriod == slowPeriod && cacheSimpleMACrossover[idx].MovingAverageType == movingAverageType && cacheSimpleMACrossover[idx].ShowArrows == showArrows && cacheSimpleMACrossover[idx].ShowTextLabels == showTextLabels && cacheSimpleMACrossover[idx].EnableAlerts == enableAlerts && cacheSimpleMACrossover[idx].ArrowOffset == arrowOffset && cacheSimpleMACrossover[idx].EqualsInput(input))
                        return cacheSimpleMACrossover[idx];
            return CacheIndicator<SimpleMACrossover>(new SimpleMACrossover(){ FastPeriod = fastPeriod, SlowPeriod = slowPeriod, MovingAverageType = movingAverageType, ShowArrows = showArrows, ShowTextLabels = showTextLabels, EnableAlerts = enableAlerts, ArrowOffset = arrowOffset }, input, ref cacheSimpleMACrossover);
        }
    }
}

namespace NinjaTrader.NinjaScript.MarketAnalyzerColumns
{
    public partial class MarketAnalyzerColumn : MarketAnalyzerColumnBase
    {
        public Indicators.SimpleMACrossover SimpleMACrossover(int fastPeriod, int slowPeriod, MAType movingAverageType, bool showArrows, bool showTextLabels, bool enableAlerts, int arrowOffset)
        {
            return indicator.SimpleMACrossover(Input, fastPeriod, slowPeriod, movingAverageType, showArrows, showTextLabels, enableAlerts, arrowOffset);
        }

        public Indicators.SimpleMACrossover SimpleMACrossover(ISeries<double> input, int fastPeriod, int slowPeriod, MAType movingAverageType, bool showArrows, bool showTextLabels, bool enableAlerts, int arrowOffset)
        {
            return indicator.SimpleMACrossover(input, fastPeriod, slowPeriod, movingAverageType, showArrows, showTextLabels, enableAlerts, arrowOffset);
        }
    }
}

namespace NinjaTrader.NinjaScript.Strategies
{
    public partial class Strategy : NinjaTrader.Gui.NinjaScript.StrategyRenderBase
    {
        public Indicators.SimpleMACrossover SimpleMACrossover(int fastPeriod, int slowPeriod, MAType movingAverageType, bool showArrows, bool showTextLabels, bool enableAlerts, int arrowOffset)
        {
            return indicator.SimpleMACrossover(Input, fastPeriod, slowPeriod, movingAverageType, showArrows, showTextLabels, enableAlerts, arrowOffset);
        }

        public Indicators.SimpleMACrossover SimpleMACrossover(ISeries<double> input, int fastPeriod, int slowPeriod, MAType movingAverageType, bool showArrows, bool showTextLabels, bool enableAlerts, int arrowOffset)
        {
            return indicator.SimpleMACrossover(input, fastPeriod, slowPeriod, movingAverageType, showArrows, showTextLabels, enableAlerts, arrowOffset);
        }
    }
}

#endregion
