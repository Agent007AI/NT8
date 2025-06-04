// AIChartAnalyzerFinal.cs - Complete Working Version with All Features
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using NinjaTrader.Cbi;
using NinjaTrader.Gui;
using NinjaTrader.Gui.Chart;
using NinjaTrader.Gui.Tools;
using NinjaTrader.Data;
using NinjaTrader.NinjaScript;
using NinjaTrader.NinjaScript.DrawingTools;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;

namespace NinjaTrader.NinjaScript.Indicators
{
    #region Data Classes
    public class EnhancedChartData
    {
        public string Symbol { get; set; }
        public string TimeFrame { get; set; }
        public double CurrentPrice { get; set; }
        public double PriceChange { get; set; }
        public double PriceChangePercent { get; set; }
        public double High5Bar { get; set; }
        public double Low5Bar { get; set; }
        public double SMA20 { get; set; }
        public double SMA50 { get; set; }
        public double PriceVsSMA20 { get; set; }
        public double Volume { get; set; }
        public double VolumeAvg { get; set; }
        public double RSI { get; set; }
        public double MACD { get; set; }
        public double MACDSignal { get; set; }
        public double BollingerUpper { get; set; }
        public double BollingerMiddle { get; set; }
        public double BollingerLower { get; set; }
        public double StochasticK { get; set; }
        public double StochasticD { get; set; }
        public double ATR { get; set; }
        public List<double> SupportLevels { get; set; }
        public List<double> ResistanceLevels { get; set; }
        public List<double> RecentHighs { get; set; }
        public List<double> RecentLows { get; set; }
        public HigherTimeframeData HigherTimeframeData { get; set; }
    }

    public class HigherTimeframeData
    {
        public string Trend { get; set; }
        public double KeyLevel { get; set; }
        public double SMA20 { get; set; }
        public double SMA50 { get; set; }
    }

    public class TradingSignal
    {
        public DateTime Timestamp { get; set; }
        public string Signal { get; set; } // BUY, SELL, HOLD
        public int Confidence { get; set; } // 1-10
        public double EntryPrice { get; set; }
        public double StopLoss { get; set; }
        public double Target { get; set; }
        public double CurrentPrice { get; set; }
        public string Reason { get; set; }
    }

    public class AIChartPattern
    {
        public DateTime Timestamp { get; set; }
        public string PatternName { get; set; }
        public string Status { get; set; } // forming, completed
        public double Target { get; set; }
        public double CurrentPrice { get; set; }
        public string Description { get; set; }
    }

    public class ChatMessage
    {
        public DateTime Timestamp { get; set; }
        public string Sender { get; set; }
        public string Message { get; set; }
    }
    #endregion

    public class AIChartAnalyzerFinal : Indicator
    {
        private HttpClient httpClient;
        private DateTime lastAnalysisTime = DateTime.MinValue;
        private string currentAnalysis = "Waiting for analysis...";
        private bool isAnalyzing = false;
        
        // Chat functionality
        private List<ChatMessage> chatHistory = new List<ChatMessage>();
        private string lastUserPrompt = "";
        private bool isProcessingChat = false;
        
        // Trading signals
        private List<TradingSignal> tradingSignals = new List<TradingSignal>();
        private TradingSignal lastSignal = null;
        
        // Pattern recognition
        private List<AIChartPattern> detectedPatterns = new List<AIChartPattern>();
        
        // Tick counting for real-time mode
        private int tickCounter = 0;
        
        // UI Elements
        private Window chatWindow;
        private TextBox chatInputBox;
        private Button sendButton;
        private ListBox chatListBox;

        #region Properties
        [NinjaScriptProperty]
        [Display(Name = "API Key", Description = "Your API Key", Order = 1, GroupName = "Parameters")]
        public string ApiKey { get; set; }

        [NinjaScriptProperty]
        [Display(Name = "AI Model", Description = "AI model to use (gpt-4, gpt-3.5-turbo, etc.)", Order = 2, GroupName = "Parameters")]
        public string AIModel { get; set; }

        [NinjaScriptProperty]
        [Range(0, 10)]
        [Display(Name = "AI Provider", Description = "0=OpenAI, 1=Claude, 2=Custom", Order = 3, GroupName = "Parameters")]
        public int Provider { get; set; }

        [NinjaScriptProperty]
        [Display(Name = "Custom API URL", Description = "For custom AI providers", Order = 3, GroupName = "Parameters")]
        public string CustomApiUrl { get; set; }

        [NinjaScriptProperty]
        [Display(Name = "Custom API Header", Description = "Header name for API key", Order = 4, GroupName = "Parameters")]
        public string CustomApiHeader { get; set; }

        [NinjaScriptProperty]
        [Range(1, int.MaxValue)]
        [Display(Name = "Analysis Interval (seconds)", Description = "How often to analyze", Order = 5, GroupName = "Parameters")]
        public int AnalysisInterval { get; set; }

        [NinjaScriptProperty]
        [Display(Name = "Include Volume", Description = "Include volume in analysis", Order = 6, GroupName = "Parameters")]
        public bool IncludeVolume { get; set; }

        [NinjaScriptProperty]
        [Display(Name = "Include RSI", Description = "Include RSI in analysis", Order = 7, GroupName = "Parameters")]
        public bool IncludeRSI { get; set; }

        [NinjaScriptProperty]
        [Display(Name = "Include MACD", Description = "Include MACD in analysis", Order = 8, GroupName = "Parameters")]
        public bool IncludeMacd { get; set; }
        
        [NinjaScriptProperty]
        [Display(Name = "Enable Auto Analysis", Description = "Enable automatic periodic analysis", Order = 9, GroupName = "Parameters")]
        public bool EnableAutoAnalysis { get; set; }
        
        [NinjaScriptProperty]
        [Display(Name = "User Prompt", Description = "Custom question about the chart", Order = 10, GroupName = "Chat")]
        public string UserPrompt { get; set; }
        
        [NinjaScriptProperty]
        [Range(5, 50)]
        [Display(Name = "Max Chat History", Description = "Maximum number of chat messages to display", Order = 11, GroupName = "Chat")]
        public int MaxChatHistory { get; set; }
        
        [NinjaScriptProperty]
        [Display(Name = "Show Chat Log", Description = "Display chat history on chart", Order = 12, GroupName = "Chat")]
        public bool ShowChatLog { get; set; }
        
        [NinjaScriptProperty]
        [Display(Name = "Use Real-Time Price", Description = "Use real-time tick data for current price", Order = 13, GroupName = "Parameters")]
        public bool UseRealTimePrice { get; set; }
        
        // NEW AI FEATURES
        [NinjaScriptProperty]
        [Display(Name = "Generate Trading Signals", Description = "Enable AI-powered trading signal generation", Order = 14, GroupName = "AI Features")]
        public bool GenerateTradingSignals { get; set; }
        
        [NinjaScriptProperty]
        [Display(Name = "Pattern Recognition", Description = "Enable chart pattern recognition", Order = 15, GroupName = "AI Features")]
        public bool EnablePatternRecognition { get; set; }
        
        [NinjaScriptProperty]
        [Display(Name = "Multi-Timeframe Analysis", Description = "Analyze multiple timeframes", Order = 16, GroupName = "AI Features")]
        public bool MultiTimeframeAnalysis { get; set; }
        
        // ENHANCED TECHNICAL ANALYSIS
        [NinjaScriptProperty]
        [Display(Name = "Include Bollinger Bands", Description = "Include Bollinger Bands in analysis", Order = 17, GroupName = "Technical Analysis")]
        public bool IncludeBollingerBands { get; set; }
        
        [NinjaScriptProperty]
        [Display(Name = "Include Stochastic", Description = "Include Stochastic oscillator", Order = 18, GroupName = "Technical Analysis")]
        public bool IncludeStochastic { get; set; }
        
        [NinjaScriptProperty]
        [Display(Name = "Include ATR", Description = "Include Average True Range", Order = 19, GroupName = "Technical Analysis")]
        public bool IncludeATR { get; set; }
        
        [NinjaScriptProperty]
        [Display(Name = "Support/Resistance Detection", Description = "Enable automatic S/R level detection", Order = 20, GroupName = "Technical Analysis")]
        public bool DetectSupportResistance { get; set; }
        
        // TRADING INTEGRATION
        [NinjaScriptProperty]
        [Display(Name = "Auto Trading", Description = "Enable automatic trade execution", Order = 21, GroupName = "Trading")]
        public bool AutoTrading { get; set; }
        
        [NinjaScriptProperty]
        [Range(0.1, 10.0)]
        [Display(Name = "Risk Per Trade %", Description = "Risk percentage per trade", Order = 22, GroupName = "Trading")]
        public double RiskPerTrade { get; set; }
        
        [NinjaScriptProperty]
        [Range(1, 10)]
        [Display(Name = "Signal Confidence Threshold", Description = "Minimum confidence for trade signals (1-10)", Order = 23, GroupName = "Trading")]
        public int SignalConfidenceThreshold { get; set; }
        
        [NinjaScriptProperty]
        [Display(Name = "Show Trading Signals", Description = "Display trading signals on chart", Order = 24, GroupName = "Trading")]
        public bool ShowTradingSignals { get; set; }
        
        [NinjaScriptProperty]
        [Display(Name = "Show Patterns", Description = "Display detected patterns on chart", Order = 25, GroupName = "Trading")]
        public bool ShowPatterns { get; set; }
        #endregion

        protected override void OnStateChange()
        {
            if (State == State.SetDefaults)
            {
                Description = @"Final Enhanced AI Chart Analyzer with Trading Signals, Pattern Recognition, and Advanced Technical Analysis";
                Name = "AI Chart Analyzer Final";
                
                Calculate = Calculate.OnBarClose;
                IsOverlay = true;
                DisplayInDataBox = false;
                DrawOnPricePanel = true;

                // Default values
                ApiKey = "";
                AIModel = "gpt-3.5-turbo";
                Provider = 0;
                CustomApiUrl = "";
                CustomApiHeader = "Authorization";
                AnalysisInterval = 30;
                IncludeVolume = true;
                IncludeRSI = true;
                IncludeMacd = true;
                EnableAutoAnalysis = true;
                UserPrompt = "";
                MaxChatHistory = 20;
                ShowChatLog = true;
                UseRealTimePrice = false;
                
                // New AI Features defaults
                GenerateTradingSignals = true;
                EnablePatternRecognition = true;
                MultiTimeframeAnalysis = false;
                
                // Enhanced Technical Analysis defaults
                IncludeBollingerBands = true;
                IncludeStochastic = true;
                IncludeATR = true;
                DetectSupportResistance = true;
                
                // Trading Integration defaults
                AutoTrading = false;
                RiskPerTrade = 1.0;
                SignalConfidenceThreshold = 7;
                ShowTradingSignals = true;
                ShowPatterns = true;
            }
            else if (State == State.Configure)
            {
                // Always use OnEachTick for real-time price updates
                if (UseRealTimePrice)
                {
                    Calculate = Calculate.OnEachTick;
                    Print("Real-time pricing enabled - switched to OnEachTick calculation");
                }
            }
            else if (State == State.DataLoaded)
            {
                // Initialize HttpClient here instead of Configure
                if (httpClient == null)
                {
                    httpClient = new HttpClient();
                    httpClient.Timeout = TimeSpan.FromSeconds(120);
                }
                
                if (ChartControl != null)
                {
                    ChartControl.PreviewKeyDown += OnChartKeyDown;
                }
                Print($"Final Enhanced Indicator loaded");
            }
            else if (State == State.Terminated)
            {
                if (ChartControl != null)
                {
                    ChartControl.PreviewKeyDown -= OnChartKeyDown;
                }
                
                if (chatWindow != null)
                {
                    ChartControl.Dispatcher.InvokeAsync(() =>
                    {
                        chatWindow.Close();
                        chatWindow = null;
                    });
                }
                
                // Properly dispose HttpClient
                if (httpClient != null)
                {
                    try
                    {
                        httpClient.CancelPendingRequests();
                        httpClient.Dispose();
                        httpClient = null;
                    }
                    catch { }
                }
            }
        }

        // Store last known real-time price
        private double lastRealTimePrice = 0;
        private DateTime lastPriceUpdate = DateTime.MinValue;
        
        protected override void OnMarketData(MarketDataEventArgs marketDataUpdate)
        {
            // Update real-time price when market data is received
            if (UseRealTimePrice && marketDataUpdate != null)
            {
                try
                {
                    if (marketDataUpdate.MarketDataType == MarketDataType.Last)
                    {
                        lastRealTimePrice = marketDataUpdate.Price;
                        lastPriceUpdate = DateTime.Now;
                        Print($"[OnMarketData] Last price updated: ${lastRealTimePrice:F2}");
                    }
                    else if (marketDataUpdate.MarketDataType == MarketDataType.Bid)
                    {
                        double ask = 0;
                        try { ask = GetCurrentAsk(); } catch { }
                        
                        if (ask > 0)
                        {
                            lastRealTimePrice = (marketDataUpdate.Price + ask) / 2.0;
                            lastPriceUpdate = DateTime.Now;
                            Print($"[OnMarketData] Bid/Ask mid updated: ${lastRealTimePrice:F2}");
                        }
                    }
                    else if (marketDataUpdate.MarketDataType == MarketDataType.Ask)
                    {
                        double bid = 0;
                        try { bid = GetCurrentBid(); } catch { }
                        
                        if (bid > 0)
                        {
                            lastRealTimePrice = (bid + marketDataUpdate.Price) / 2.0;
                            lastPriceUpdate = DateTime.Now;
                            Print($"[OnMarketData] Bid/Ask mid updated: ${lastRealTimePrice:F2}");
                        }
                    }
                }
                catch (Exception ex)
                {
                    // Silently handle thread access issues
                    // This is common when UI updates conflict with market data updates
                }
            }
        }
        
        protected override void OnBarUpdate()
        {
            if (CurrentBar < 50)
            {
                if (!isAnalyzing && !currentAnalysis.StartsWith("Error:") && !currentAnalysis.StartsWith("Waiting for sufficient chart data..."))
                {
                    currentAnalysis = "Waiting for sufficient chart data...";
                }
                DisplayAnalysis();
                return;
            }

            // Force real-time price update on each bar for 1-minute charts
            if (State == State.Realtime && BarsPeriod.BarsPeriodType == BarsPeriodType.Minute && BarsPeriod.Value == 1)
            {
                double currentRealPrice = GetRealTimePrice();
                if (Math.Abs(currentRealPrice - lastRealTimePrice) > 0.5) // If price moved more than 0.5 points
                {
                    Print($"[OnBarUpdate] Significant price movement detected: ${lastRealTimePrice:F2} -> ${currentRealPrice:F2}");
                }
            }

            // Check for new user prompt
            if (!string.IsNullOrEmpty(UserPrompt) && UserPrompt != lastUserPrompt && !isProcessingChat)
            {
                lastUserPrompt = UserPrompt;
                ProcessUserPrompt(UserPrompt);
            }

            bool shouldAnalyze = false;
            
            if (UseRealTimePrice && Calculate == Calculate.OnEachTick)
            {
                tickCounter++;
                shouldAnalyze = (tickCounter % 10 == 0) || IsFirstTickOfBar;
            }
            else
            {
                shouldAnalyze = true;
            }

            if (EnableAutoAnalysis && shouldAnalyze && 
                (DateTime.Now - lastAnalysisTime).TotalSeconds >= AnalysisInterval && 
                !isAnalyzing && !isProcessingChat)
            {
                if (string.IsNullOrEmpty(ApiKey))
                {
                    if (!currentAnalysis.Contains("API Key not set")) {
                        currentAnalysis = "Error: API Key not set.";
                        DisplayAnalysis();
                    }
                    lastAnalysisTime = DateTime.Now;
                    return;
                }

                EnhancedChartData chartDataForAnalysis = CollectEnhancedChartData();

                if (chartDataForAnalysis == null)
                {
                    if (!isAnalyzing && !currentAnalysis.StartsWith("Error:") && !currentAnalysis.StartsWith("Waiting for sufficient data"))
                    {
                        currentAnalysis = "Waiting for sufficient data for analysis calculation...";
                        DisplayAnalysis();
                    }
                    return;
                }
                
                isAnalyzing = true;
                lastAnalysisTime = DateTime.Now;
                currentAnalysis = "🤖 Analyzing chart with enhanced features...";
                DisplayAnalysis();

                Task.Run(() => AnalyzeChartAsync(chartDataForAnalysis, null));
            }

            DisplayAnalysis();
            DisplayTradingSignals();
            DisplayPatterns();
        }
        
        private double GetRealTimePrice()
        {
            try
            {
                // Method 1: For 1-minute charts in real-time, always prioritize current market data
                if (State == State.Realtime && BarsPeriod.BarsPeriodType == BarsPeriodType.Minute && BarsPeriod.Value == 1)
                {
                    // Try bid/ask first for most accurate price
                    double bid = 0;
                    double ask = 0;
                    
                    try { bid = GetCurrentBid(); } catch { }
                    try { ask = GetCurrentAsk(); } catch { }
                    
                    if (bid > 0 && ask > 0)
                    {
                        double midPrice = (bid + ask) / 2.0;
                        Print($"[PRICE] 1-min Real-time Bid/Ask: ${midPrice:F2} (Bid: ${bid:F2}, Ask: ${ask:F2})");
                        lastRealTimePrice = midPrice;
                        lastPriceUpdate = DateTime.Now;
                        return midPrice;
                    }
                }
                
                // Method 2: If we're using tick-by-tick calculation and in real-time
                if (State == State.Realtime && Calculate == Calculate.OnEachTick && !IsFirstTickOfBar)
                {
                    // For real-time tick, Close[0] is the current price
                    double currentClose = Close[0];
                    Print($"[PRICE] Using real-time tick: ${currentClose:F2}");
                    lastRealTimePrice = currentClose;
                    lastPriceUpdate = DateTime.Now;
                    return currentClose;
                }
                
                // Method 3: Use stored real-time price if very recent (within 1 second)
                if (UseRealTimePrice && lastRealTimePrice > 0 && (DateTime.Now - lastPriceUpdate).TotalSeconds < 1)
                {
                    Print($"[PRICE] Using cached real-time: ${lastRealTimePrice:F2}");
                    return lastRealTimePrice;
                }
                
                // Method 4: Try market data
                if (State == State.Realtime)
                {
                    double bid = 0;
                    double ask = 0;
                    
                    try { bid = GetCurrentBid(); } catch { }
                    try { ask = GetCurrentAsk(); } catch { }
                    
                    if (bid > 0 || ask > 0)
                    {
                        double price = bid > 0 && ask > 0 ? (bid + ask) / 2.0 : (bid > 0 ? bid : ask);
                        Print($"[PRICE] Using market data: ${price:F2}");
                        lastRealTimePrice = price;
                        lastPriceUpdate = DateTime.Now;
                        return price;
                    }
                }
                
                // IMPORTANT: For 1-minute real-time bars, Close[0] is NOT the current price
                // It's the close of the last completed bar. We need to avoid using it.
                if (State == State.Realtime && BarsPeriod.BarsPeriodType == BarsPeriodType.Minute)
                {
                    // Log warning that we're falling back to potentially stale data
                    Print($"[PRICE] WARNING: No real-time price available, using last bar close: ${Close[0]:F2} (may be stale on {BarsPeriod.Value}-minute chart)");
                }
                
                // Fallback: Use the most recent bar close
                double fallbackPrice = Close[0];
                Print($"[PRICE] Using fallback close: ${fallbackPrice:F2}");
                return fallbackPrice;
            }
            catch (Exception ex)
            {
                Print($"[PRICE] Error getting price: {ex.Message}");
                return Close[0];
            }
        }
        
        private void ProcessUserPrompt(string prompt)
        {
            if (string.IsNullOrEmpty(ApiKey))
            {
                AddChatMessage("System", "Error: API Key not set. Please configure in indicator settings.");
                return;
            }

            // Force collection of fresh data with real-time price
            EnhancedChartData chartData = CollectEnhancedChartData();
            if (chartData == null)
            {
                AddChatMessage("System", "Error: Insufficient chart data for analysis.");
                return;
            }

            // If asking about price, force a real-time update
            if (prompt.ToLower().Contains("price") || prompt.ToLower().Contains("current") || prompt.ToLower().Contains("now"))
            {
                double currentRealTimePrice = GetRealTimePrice();
                Print($"[USER PROMPT] Price question detected. Real-time price: ${currentRealTimePrice:F2}");
                chartData.CurrentPrice = currentRealTimePrice;
            }

            isProcessingChat = true;
            AddChatMessage("User", prompt);
            AddChatMessage("AI", "Processing your question...");

            Task.Run(() => AnalyzeChartAsync(chartData, prompt));
        }
        
        private void AddChatMessage(string sender, string message)
        {
            var chatMsg = new ChatMessage
            {
                Timestamp = DateTime.Now,
                Sender = sender,
                Message = message
            };
            
            chatHistory.Add(chatMsg);
            
            while (chatHistory.Count > MaxChatHistory)
            {
                chatHistory.RemoveAt(0);
            }
            
            if (ChartControl != null && ChartPanel != null)
            {
                ChartControl.Dispatcher.InvokeAsync(DisplayAnalysis);
            }
        }
        
        private void UpdateLastChatMessage(string sender, string newMessage)
        {
            if (chatHistory.Count > 0 && chatHistory.Last().Sender == sender)
            {
                chatHistory[chatHistory.Count - 1].Message = newMessage;
                
                if (ChartControl != null && ChartPanel != null)
                {
                    ChartControl.Dispatcher.InvokeAsync(DisplayAnalysis);
                }
            }
        }

        private async Task AnalyzeChartAsync(EnhancedChartData chartData, string userPrompt = null)
        {
            try
            {
                string prompt;
                bool isUserQuery = !string.IsNullOrEmpty(userPrompt);
                
                if (isUserQuery)
                {
                    prompt = BuildCustomPrompt(chartData, userPrompt);
                }
                else
                {
                    prompt = BuildEnhancedPrompt(chartData);
                }
                
                string response = "";

                if (Provider == 0) response = await CallOpenAI(prompt);
                else if (Provider == 1) response = await CallClaude(prompt);
                else if (Provider == 2) response = await CallCustomAPI(prompt);

                if (isUserQuery)
                {
                    UpdateLastChatMessage("AI", response);
                }
                else
                {
                    currentAnalysis = response;
                    
                    if (GenerateTradingSignals)
                    {
                        ParseTradingSignals(response, chartData);
                    }
                    
                    if (EnablePatternRecognition)
                    {
                        ParseChartPatterns(response, chartData);
                    }
                }
            }
            catch (Exception e)
            {
                if (!string.IsNullOrEmpty(userPrompt))
                {
                    UpdateLastChatMessage("AI", $"Error: {e.Message}");
                }
                else
                {
                    currentAnalysis = $"Error: {e.Message}";
                }
                Print($"AI Analysis Error: {e.Message}");
            }
            finally
            {
                isAnalyzing = false;
                isProcessingChat = false;
                if (ChartControl != null && ChartPanel != null)
                {
                    ChartControl.Dispatcher.InvokeAsync(DisplayAnalysis);
                }
            }
        }

        private EnhancedChartData CollectEnhancedChartData()
        {
            try
            {
                MACD macdIndicator = MACD(12, 26, 9);
                Bollinger bollingerBands = Bollinger(2, 20);
                Stochastics stochastic = Stochastics(7, 14, 3);
                ATR atr = ATR(14);

                // Get the most accurate current price
                double currentPrice = Close[0];
                
                if (UseRealTimePrice)
                {
                    currentPrice = GetRealTimePrice();
                    
                    // Additional validation - ensure we have a reasonable price
                    if (currentPrice <= 0 || Math.Abs(currentPrice - Close[0]) > Close[0] * 0.5)
                    {
                        Print($"Warning: Real-time price ${currentPrice:F2} seems invalid, using Close[0] ${Close[0]:F2}");
                        currentPrice = Close[0];
                    }
                }

                var data = new EnhancedChartData
                {
                    Symbol = Instrument.FullName,
                    TimeFrame = BarsPeriod.ToString(),
                    CurrentPrice = currentPrice,
                    PriceChange = currentPrice - Close[1],
                    PriceChangePercent = (Close[1] != 0) ? ((currentPrice - Close[1]) / Close[1]) * 100 : 0,
                    High5Bar = MAX(High, 5)[0],
                    Low5Bar = MIN(Low, 5)[0],
                    SMA20 = SMA(20)[0],
                    SMA50 = SMA(50)[0],
                };
                
                double sma20Value = data.SMA20;
                data.PriceVsSMA20 = sma20Value != 0 ? ((currentPrice - sma20Value) / sma20Value) * 100 : 0;
                data.Volume = IncludeVolume && CurrentBar > 0 ? Volume[0] : 0;
                data.VolumeAvg = (IncludeVolume && CurrentBar >= 20) ? SMA(Volume, 20)[0] : 0;
                data.RSI = (IncludeRSI && CurrentBar >= 14) ? RSI(14, 3)[0] : 50;
                data.MACD = (IncludeMacd && CurrentBar >= 26) ? macdIndicator.Default[0] : 0;
                data.MACDSignal = (IncludeMacd && CurrentBar >= 26) ? macdIndicator.Avg[0] : 0;
                
                if (IncludeBollingerBands && CurrentBar >= 20)
                {
                    data.BollingerUpper = bollingerBands.Upper[0];
                    data.BollingerMiddle = bollingerBands.Middle[0];
                    data.BollingerLower = bollingerBands.Lower[0];
                }
                else
                {
                    data.BollingerUpper = data.BollingerMiddle = data.BollingerLower = currentPrice;
                }
                
                if (IncludeStochastic && CurrentBar >= 14)
                {
                    data.StochasticK = stochastic.K[0];
                    data.StochasticD = stochastic.D[0];
                }
                else
                {
                    data.StochasticK = data.StochasticD = 50;
                }
                
                if (IncludeATR && CurrentBar >= 14)
                {
                    data.ATR = atr[0];
                }
                else
                {
                    data.ATR = 0;
                }
                
                if (DetectSupportResistance)
                {
                    data.SupportLevels = CalculateSupportLevels();
                    data.ResistanceLevels = CalculateResistanceLevels();
                }
                else
                {
                    data.SupportLevels = new List<double>();
                    data.ResistanceLevels = new List<double>();
                }
                
                data.RecentHighs = new List<double>();
                data.RecentLows = new List<double>();
                for (int i = 0; i < Math.Min(20, CurrentBar + 1); i++)
                {
                    data.RecentHighs.Add(High[i]);
                    data.RecentLows.Add(Low[i]);
                }
                
                if (MultiTimeframeAnalysis)
                {
                    data.HigherTimeframeData = GetHigherTimeframeData();
                }
                
                // Log the price being sent to AI
                Print($"[DATA COLLECTION] Sending to AI - Current Price: ${currentPrice:F2}, Close[0]: ${Close[0]:F2}");
                
                return data;
            }
            catch (Exception ex)
            {
                Print($"Error collecting chart data: {ex.Message}");
                return null;
            }
        }
        
        private List<double> CalculateSupportLevels()
        {
            var supports = new List<double>();
            int lookback = Math.Min(100, CurrentBar);
            var priceLevels = new Dictionary<double, int>();
            
            // Find swing lows
            for (int i = 2; i < lookback - 2; i++)
            {
                if (Low[i] < Low[i-1] && Low[i] < Low[i+1] && 
                    Low[i] < Low[i-2] && Low[i] < Low[i+2])
                {
                    // Round to nearest tick to group similar levels
                    double roundedLevel = Math.Round(Low[i] / TickSize) * TickSize;
                    
                    if (priceLevels.ContainsKey(roundedLevel))
                        priceLevels[roundedLevel]++;
                    else
                        priceLevels[roundedLevel] = 1;
                }
            }
            
            // Sort by frequency and strength
            var strongLevels = priceLevels.OrderByDescending(x => x.Value).Take(5);
            
            foreach (var level in strongLevels)
            {
                // Only include levels that were touched multiple times
                if (level.Value >= 2)
                {
                    supports.Add(level.Key);
                }
            }
            
            return supports.OrderByDescending(x => x).Take(3).ToList();
        }
        
        private List<double> CalculateResistanceLevels()
        {
            var resistances = new List<double>();
            int lookback = Math.Min(100, CurrentBar);
            var priceLevels = new Dictionary<double, int>();
            
            // Find swing highs
            for (int i = 2; i < lookback - 2; i++)
            {
                if (High[i] > High[i-1] && High[i] > High[i+1] && 
                    High[i] > High[i-2] && High[i] > High[i+2])
                {
                    // Round to nearest tick to group similar levels
                    double roundedLevel = Math.Round(High[i] / TickSize) * TickSize;
                    
                    if (priceLevels.ContainsKey(roundedLevel))
                        priceLevels[roundedLevel]++;
                    else
                        priceLevels[roundedLevel] = 1;
                }
            }
            
            // Sort by frequency and strength
            var strongLevels = priceLevels.OrderByDescending(x => x.Value).Take(5);
            
            foreach (var level in strongLevels)
            {
                // Only include levels that were touched multiple times
                if (level.Value >= 2)
                {
                    resistances.Add(level.Key);
                }
            }
            
            return resistances.OrderBy(x => x).Take(3).ToList();
        }
        
        private HigherTimeframeData GetHigherTimeframeData()
        {
            try
            {
                // This is a simplified implementation
                // In a real scenario, you'd need to add a secondary data series
                var htfData = new HigherTimeframeData();
                
                // Calculate longer-term moving averages as proxy for higher timeframe
                if (CurrentBar >= 200)
                {
                    double sma100 = SMA(100)[0];
                    double sma200 = SMA(200)[0];
                    
                    htfData.SMA20 = sma100;  // Using 100 SMA as proxy for HTF 20 SMA
                    htfData.SMA50 = sma200;  // Using 200 SMA as proxy for HTF 50 SMA
                    
                    if (Close[0] > sma100 && sma100 > sma200)
                    {
                        htfData.Trend = "Strong Uptrend";
                        htfData.KeyLevel = sma100;
                    }
                    else if (Close[0] < sma100 && sma100 < sma200)
                    {
                        htfData.Trend = "Strong Downtrend";
                        htfData.KeyLevel = sma100;
                    }
                    else
                    {
                        htfData.Trend = "Consolidation";
                        htfData.KeyLevel = (sma100 + sma200) / 2;
                    }
                }
                else
                {
                    htfData.Trend = "Insufficient Data";
                    htfData.KeyLevel = Close[0];
                }
                
                return htfData;
            }
            catch (Exception ex)
            {
                Print($"Error in GetHigherTimeframeData: {ex.Message}");
                return new HigherTimeframeData { Trend = "Error", KeyLevel = Close[0] };
            }
        }

        private string BuildEnhancedPrompt(EnhancedChartData data)
        {
            // CRITICAL: For 1-minute charts, ensure we have real-time price
            if (BarsPeriod.BarsPeriodType == BarsPeriodType.Minute && BarsPeriod.Value == 1)
            {
                double latestPrice = GetRealTimePrice();
                if (Math.Abs(latestPrice - data.CurrentPrice) > 1)
                {
                    Print($"[PROMPT] Updating 1-min price from ${data.CurrentPrice:F2} to ${latestPrice:F2}");
                    data.CurrentPrice = latestPrice;
                }
            }
            
            // Build a more concise prompt to reduce API processing time
            var prompt = $@"Analyze this {data.TimeFrame} trading chart:

REAL-TIME MARKET DATA (NOT HISTORICAL):
{data.Symbol}
**CURRENT LIVE PRICE: ${data.CurrentPrice:F2}** (This is the actual market price RIGHT NOW at {DateTime.Now:HH:mm:ss})
Previous Bar Close: ${Close[1]:F2}
Change: {data.PriceChangePercent:F2}%

IMPORTANT: You are analyzing a {BarsPeriod.Value}-minute chart. The current price of ${data.CurrentPrice:F2} is the LIVE market price, not a historical close.

TECHNICAL ANALYSIS:
Trend: {(data.SMA20 > data.SMA50 ? "Uptrend" : "Downtrend")} | Price vs SMA20: {data.PriceVsSMA20:F2}%";

            // Only include enabled indicators
            if (IncludeRSI)
                prompt += $"\nRSI: {data.RSI:F2}";
            
            if (IncludeMacd && Math.Abs(data.MACD) > 0.0001)
                prompt += $"\nMACD: {data.MACD:F4}";
            
            if (IncludeBollingerBands && data.BollingerUpper > 0)
                prompt += $"\nBollinger: ${data.BollingerLower:F2} - ${data.BollingerUpper:F2}";

            prompt += "\n\nProvide analysis that is relevant to the CURRENT price level of $" + data.CurrentPrice.ToString("F2") + ".";
            prompt += "\nDo NOT reference distant price levels unless they are major support/resistance.";
            prompt += "\nFocus on price action and levels within 1-2% of current price for this short timeframe.";

            if (GenerateTradingSignals)
            {
                prompt += "\n\nSIGNAL: [BUY/SELL/HOLD] | CONFIDENCE: [1-10] | ENTRY: $[price] | STOP: $[price] | TARGET: $[price]";
                prompt += "\nUse realistic stops and targets appropriate for a " + BarsPeriod.Value + "-minute timeframe.";
            }

            prompt += "\n\nBe concise. Focus on actionable insights for the current price of $" + data.CurrentPrice.ToString("F2") + ".";

            return prompt;
        }
        
        private string BuildCustomPrompt(EnhancedChartData data, string userQuestion)
        {
            // Always get the absolute latest price for price questions
            if (userQuestion.ToLower().Contains("price") || userQuestion.ToLower().Contains("current") || userQuestion.ToLower().Contains("now"))
            {
                double latestPrice = GetRealTimePrice();
                
                // Force update with the very latest price
                data.CurrentPrice = latestPrice;
                data.PriceChange = latestPrice - Close[1];
                data.PriceChangePercent = (Close[1] != 0) ? ((latestPrice - Close[1]) / Close[1]) * 100 : 0;
                
                Print($"[PROMPT] Price question detected. Using latest price: ${latestPrice:F2}");
            }
            
            var prompt = $@"You are an expert technical analyst with access to REAL-TIME market data.

USER QUESTION: {userQuestion}

CRITICAL: The current real-time price is EXACTLY ${data.CurrentPrice:F2}. This is the LIVE market price RIGHT NOW, not a historical price.

REAL-TIME MARKET DATA:
Symbol: {data.Symbol} | Timeframe: {data.TimeFrame}
Current Market Price: ${data.CurrentPrice:F2} (LIVE - Last Updated: {DateTime.Now:HH:mm:ss})
Previous Bar Close: ${Close[1]:F2}
Change from Previous: ${data.PriceChange:F2} ({data.PriceChangePercent:F2}%)
Today's Range: ${data.Low5Bar:F2} - ${data.High5Bar:F2}

TECHNICAL INDICATORS:
20 SMA: ${data.SMA20:F2} | 50 SMA: ${data.SMA50:F2}
Price vs 20 SMA: {data.PriceVsSMA20:F2}%";

            if (IncludeVolume && data.Volume > 0)
                prompt += $"\nVolume: {data.Volume:N0} (Avg: {data.VolumeAvg:N0})";
            if (IncludeRSI)
                prompt += $"\nRSI: {data.RSI:F2}";
            if (IncludeMacd)
                prompt += $"\nMACD: {data.MACD:F4}, Signal: {data.MACDSignal:F4}";
            if (IncludeBollingerBands && data.BollingerUpper > 0)
                prompt += $"\nBollinger: Upper ${data.BollingerUpper:F2}, Lower ${data.BollingerLower:F2}";
            if (IncludeStochastic)
                prompt += $"\nStochastic: %K {data.StochasticK:F2}, %D {data.StochasticD:F2}";
            if (IncludeATR && data.ATR > 0)
                prompt += $"\nATR: {data.ATR:F4}";

            prompt += $@"

IMPORTANT INSTRUCTIONS:
1. When answering about the current price, ALWAYS use ${data.CurrentPrice:F2} as this is the real-time market price.
2. Do NOT use historical bar closes when asked about current price.
3. Be specific and use the exact price provided above.
4. If asked 'what is the current price', simply state: The current price is ${data.CurrentPrice:F2}

Provide a detailed answer based on this real-time data.";
            
            return prompt;
        }
        
        private void ParseTradingSignals(string response, EnhancedChartData data)
        {
            try
            {
                Print($"[SIGNAL PARSER] Checking response for trading signals...");
                
                var signalMatch = System.Text.RegularExpressions.Regex.Match(response, 
                    @"SIGNAL:\s*(BUY|SELL|HOLD)\s*\|\s*CONFIDENCE:\s*(\d+)\s*\|\s*ENTRY:\s*\$?([\d.]+)\s*\|\s*STOP:\s*\$?([\d.]+)\s*\|\s*TARGET:\s*\$?([\d.]+)",
                    System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                
                if (signalMatch.Success)
                {
                    var signal = new TradingSignal
                    {
                        Timestamp = DateTime.Now,
                        Signal = signalMatch.Groups[1].Value.ToUpper(),
                        Confidence = int.Parse(signalMatch.Groups[2].Value),
                        EntryPrice = double.Parse(signalMatch.Groups[3].Value),
                        StopLoss = double.Parse(signalMatch.Groups[4].Value),
                        Target = double.Parse(signalMatch.Groups[5].Value),
                        CurrentPrice = data.CurrentPrice
                    };
                    
                    Print($"[SIGNAL PARSER] Found signal: {signal.Signal} with confidence {signal.Confidence}");
                    
                    // Store signal even if below threshold for history
                    tradingSignals.Add(signal);
                    
                    if (signal.Confidence >= SignalConfidenceThreshold)
                    {
                        lastSignal = signal;
                        Print($"[SIGNAL PARSER] Signal meets threshold - displaying");
                        
                        if (AutoTrading && IsValidTradingSignal(signal))
                        {
                            ExecuteTrade(signal);
                        }
                    }
                    else
                    {
                        Print($"[SIGNAL PARSER] Signal confidence {signal.Confidence} below threshold {SignalConfidenceThreshold}");
                    }
                    
                    while (tradingSignals.Count > 20) // Keep more history
                    {
                        tradingSignals.RemoveAt(0);
                    }
                    
                    // Force immediate display update
                    if (ChartControl != null)
                    {
                        ChartControl.Dispatcher.InvokeAsync(() => 
                        {
                            DisplayTradingSignals();
                            ChartControl.InvalidateVisual();
                        });
                    }
                }
                else
                {
                    Print("[SIGNAL PARSER] No trading signal found in response");
                    
                    // Also check for less structured signals
                    if (response.ToUpper().Contains("BUY") || response.ToUpper().Contains("SELL"))
                    {
                        Print("[SIGNAL PARSER] Response contains BUY/SELL but not in expected format");
                    }
                }
            }
            catch (Exception ex)
            {
                Print($"[SIGNAL PARSER] Error parsing trading signals: {ex.Message}");
            }
        }
        
        private void ParseChartPatterns(string response, EnhancedChartData data)
        {
            try
            {
                var patternMatches = System.Text.RegularExpressions.Regex.Matches(response,
                    @"PATTERN:\s*([^|]+)\s*\|\s*STATUS:\s*([^|]+)\s*\|\s*TARGET:\s*\$?([\d.]+)",
                    System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                
                foreach (System.Text.RegularExpressions.Match match in patternMatches)
                {
                    var pattern = new AIChartPattern
                    {
                        Timestamp = DateTime.Now,
                        PatternName = match.Groups[1].Value.Trim(),
                        Status = match.Groups[2].Value.Trim(),
                        Target = double.Parse(match.Groups[3].Value),
                        CurrentPrice = data.CurrentPrice
                    };
                    
                    detectedPatterns.Add(pattern);
                }
                
                while (detectedPatterns.Count > 5)
                {
                    detectedPatterns.RemoveAt(0);
                }
            }
            catch (Exception ex)
            {
                Print($"Error parsing chart patterns: {ex.Message}");
            }
        }
        
        private bool IsValidTradingSignal(TradingSignal signal)
        {
            // Validate the signal before trading
            if (signal.StopLoss <= 0 || signal.Target <= 0 || signal.EntryPrice <= 0)
            {
                Print("Invalid signal: Price levels must be positive");
                return false;
            }
            
            // Check risk/reward ratio
            double risk = Math.Abs(signal.EntryPrice - signal.StopLoss);
            double reward = Math.Abs(signal.Target - signal.EntryPrice);
            double rrRatio = reward / risk;
            
            if (rrRatio < 1.5)
            {
                Print($"Signal rejected: Risk/Reward ratio {rrRatio:F2} is below minimum 1.5");
                return false;
            }
            
            // Note: In an indicator, we cannot check positions directly
            // This would need to be implemented in a Strategy
            
            return true;
        }
        
        private void ExecuteTrade(TradingSignal signal)
        {
            try
            {
                if (!AutoTrading || !IsValidTradingSignal(signal))
                    return;
                
                Print($"[AUTO-TRADE SIGNAL] Signal: {signal.Signal} | Confidence: {signal.Confidence}/10");
                Print($"[AUTO-TRADE SIGNAL] Entry: ${signal.EntryPrice:F2} | Stop: ${signal.StopLoss:F2} | Target: ${signal.Target:F2}");
                
                // Calculate suggested position size based on risk
                double defaultAccountSize = 100000; // Default account size for position sizing
                double riskAmount = defaultAccountSize * (RiskPerTrade / 100);
                double stopDistance = Math.Abs(signal.EntryPrice - signal.StopLoss);
                double pointValue = Instrument.MasterInstrument.PointValue;
                int quantity = (int)(riskAmount / (stopDistance * pointValue));
                
                // Ensure minimum quantity
                quantity = Math.Max(1, Math.Min(quantity, 10)); // Cap at 10 for safety
                
                Print($"[AUTO-TRADE SIGNAL] Suggested Quantity: {quantity} contracts");
                Print($"[AUTO-TRADE SIGNAL] Risk Amount: ${riskAmount:F2} | Stop Distance: ${stopDistance:F2}");
                
                // Draw visual signal on chart
                if (signal.Signal == "BUY")
                {
                    Draw.VerticalLine(this, "BuySignal" + CurrentBar, 0, Brushes.LimeGreen, DashStyleHelper.Solid, 2);
                    Draw.Text(this, "BuyText" + CurrentBar, "BUY\n" + quantity, 0, Low[0] - TickSize * 10, Brushes.LimeGreen);
                    
                    // Store signal information for Strategy to read
                    Draw.TextFixed(this, "LastSignal", 
                        $"LAST SIGNAL: BUY @ ${signal.EntryPrice:F2}\nQty: {quantity} | Stop: ${signal.StopLoss:F2} | Target: ${signal.Target:F2}",
                        TextPosition.BottomLeft, Brushes.LimeGreen, new Gui.Tools.SimpleFont("Arial", 12) { Bold = true },
                        Brushes.Black, Brushes.DarkGreen, 90);
                }
                else if (signal.Signal == "SELL")
                {
                    Draw.VerticalLine(this, "SellSignal" + CurrentBar, 0, Brushes.Red, DashStyleHelper.Solid, 2);
                    Draw.Text(this, "SellText" + CurrentBar, "SELL\n" + quantity, 0, High[0] + TickSize * 10, Brushes.Red);
                    
                    // Store signal information for Strategy to read
                    Draw.TextFixed(this, "LastSignal", 
                        $"LAST SIGNAL: SELL @ ${signal.EntryPrice:F2}\nQty: {quantity} | Stop: ${signal.StopLoss:F2} | Target: ${signal.Target:F2}",
                        TextPosition.BottomLeft, Brushes.Red, new Gui.Tools.SimpleFont("Arial", 12) { Bold = true },
                        Brushes.Black, Brushes.DarkRed, 90);
                }
                
                // Note: Actual trade execution must be done in a Strategy, not an Indicator
                Print("[AUTO-TRADE SIGNAL] Signal generated. To execute trades, use this indicator with a companion Strategy.");
            }
            catch (Exception ex)
            {
                Print($"[AUTO-TRADE SIGNAL] Error generating trade signal: {ex.Message}");
            }
        }
        
        #region API Methods
        private async Task<string> CallOpenAI(string prompt)
        {
            try
            {
                // Check if httpClient is disposed or null
                if (httpClient == null)
                {
                    Print("[OpenAI] HttpClient is null - reinitializing");
                    httpClient = new HttpClient();
                    httpClient.Timeout = TimeSpan.FromSeconds(120);
                }
                
                // Use the model specified by the user
                string modelToUse = string.IsNullOrWhiteSpace(AIModel) ? "gpt-3.5-turbo" : AIModel;
                Print($"[OpenAI] Using model: {modelToUse}");
                
                var requestBody = new
                {
                    model = modelToUse,
                    messages = new[]
                    {
                        new { role = "system", content = "You are an expert trading analyst. Provide clear, actionable analysis. Keep responses concise." },
                        new { role = "user", content = prompt }
                    },
                    temperature = 0.7,
                    max_tokens = 300
                };

                var json = JsonConvert.SerializeObject(requestBody);
                var content = new StringContent(json, Encoding.UTF8, "application/json");
                
                using (var request = new HttpRequestMessage(HttpMethod.Post, "https://api.openai.com/v1/chat/completions"))
                {
                    request.Headers.Add("Authorization", $"Bearer {ApiKey}");
                    request.Content = content;
                    
                    Print($"[OpenAI] Sending request to OpenAI API...");
                    
                    using (var response = await httpClient.SendAsync(request))
                    {
                        var responseString = await response.Content.ReadAsStringAsync();

                        if (!response.IsSuccessStatusCode)
                        {
                            Print($"[OpenAI] API Error: {response.StatusCode}");
                            
                            // Parse error message if available
                            try
                            {
                                dynamic errorResult = JsonConvert.DeserializeObject(responseString);
                                string errorMessage = errorResult?.error?.message ?? responseString;
                                return $"Error: {response.StatusCode} - {errorMessage}";
                            }
                            catch
                            {
                                return $"Error: {response.StatusCode} - {responseString}";
                            }
                        }

                        Print($"[OpenAI] Response received successfully");
                        dynamic result = JsonConvert.DeserializeObject(responseString);
                        return result.choices[0].message.content.ToString();
                    }
                }
            }
            catch (ObjectDisposedException)
            {
                Print("[OpenAI] HttpClient was disposed - this can happen during indicator reload");
                return "Error: Connection was closed. Please wait a moment and try again.";
            }
            catch (TaskCanceledException)
            {
                Print("[OpenAI] Request timed out - consider increasing timeout or reducing prompt complexity");
                return "Error: Request timed out. The analysis is taking too long. Try disabling some indicators or reducing the analysis complexity.";
            }
            catch (HttpRequestException ex)
            {
                Print($"[OpenAI] Network error: {ex.Message}");
                return $"Error: Network issue - {ex.Message}. Please check your internet connection.";
            }
            catch (Exception ex)
            {
                Print($"[OpenAI] Unexpected error: {ex.Message}");
                return $"Error calling OpenAI: {ex.Message}";
            }
        }

        private async Task<string> CallClaude(string prompt)
        {
            try
            {
                var requestBody = new
                {
                    model = "claude-3-opus-20240229",
                    messages = new[]
                    {
                        new { role = "user", content = prompt }
                    },
                    max_tokens = 500
                };

                var json = JsonConvert.SerializeObject(requestBody);
                var content = new StringContent(json, Encoding.UTF8, "application/json");
                
                httpClient.DefaultRequestHeaders.Clear();
                httpClient.DefaultRequestHeaders.Add("x-api-key", ApiKey);
                httpClient.DefaultRequestHeaders.Add("anthropic-version", "2023-06-01");

                var response = await httpClient.PostAsync("https://api.anthropic.com/v1/messages", content);
                var responseString = await response.Content.ReadAsStringAsync();

                if (!response.IsSuccessStatusCode)
                {
                    return $"Error: {response.StatusCode} - {responseString}";
                }

                dynamic result = JsonConvert.DeserializeObject(responseString);
                return result.content[0].text;
            }
            catch (Exception ex)
            {
                return $"Error calling Claude: {ex.Message}";
            }
        }

        private async Task<string> CallCustomAPI(string prompt)
        {
            try
            {
                var requestBody = new { prompt = prompt };
                var json = JsonConvert.SerializeObject(requestBody);
                var content = new StringContent(json, Encoding.UTF8, "application/json");
                
                httpClient.DefaultRequestHeaders.Clear();
                httpClient.DefaultRequestHeaders.Add(CustomApiHeader, ApiKey);

                var response = await httpClient.PostAsync(CustomApiUrl, content);
                var responseString = await response.Content.ReadAsStringAsync();

                if (!response.IsSuccessStatusCode)
                {
                    return $"Error: {response.StatusCode} - {responseString}";
                }

                return responseString;
            }
            catch (Exception ex)
            {
                return $"Error calling Custom API: {ex.Message}";
            }
        }
        #endregion
        
        #region Display Methods
        private void DisplayAnalysis()
        {
            if (ChartControl == null || ChartPanel == null) return;

            // Add current price to display
            double currentPrice = GetRealTimePrice();
            string priceDisplay = $"📊 CURRENT PRICE: ${currentPrice:F2} (Updated: {DateTime.Now:HH:mm:ss})\n";
            
            string displayText = priceDisplay + "─────────────────────\n" + currentAnalysis;
            
            if (ShowChatLog && chatHistory.Count > 0)
            {
                displayText = priceDisplay + "=== CHAT HISTORY ===\n";
                int startIndex = Math.Max(0, chatHistory.Count - 5);
                
                for (int i = startIndex; i < chatHistory.Count; i++)
                {
                    var msg = chatHistory[i];
                    displayText += $"[{msg.Timestamp:HH:mm}] {msg.Sender}: {msg.Message}\n";
                }
                displayText += "\n=== ANALYSIS ===\n" + currentAnalysis;
            }

            Draw.TextFixed(this, "AIAnalysis", displayText, 
                TextPosition.TopLeft, 
                Brushes.White, 
                new Gui.Tools.SimpleFont("Arial", 10),
                Brushes.Black, 
                Brushes.DarkBlue, 
                70);
        }
        
        private void DisplayTradingSignals()
        {
            if (!ShowTradingSignals || ChartControl == null || ChartPanel == null) return;
            
            // Display current signal if available
            if (lastSignal != null && (DateTime.Now - lastSignal.Timestamp).TotalMinutes < 60)
            {
                string signalText = $"{lastSignal.Signal} Signal (Conf: {lastSignal.Confidence}/10)\n";
                signalText += $"Entry: ${lastSignal.EntryPrice:F2} | Stop: ${lastSignal.StopLoss:F2} | Target: ${lastSignal.Target:F2}";
                
                Draw.TextFixed(this, "TradingSignal", signalText,
                    TextPosition.TopRight,
                    lastSignal.Signal == "BUY" ? Brushes.LimeGreen : lastSignal.Signal == "SELL" ? Brushes.Red : Brushes.Yellow,
                    new Gui.Tools.SimpleFont("Arial", 12) { Bold = true },
                    Brushes.Black,
                    lastSignal.Signal == "BUY" ? Brushes.DarkGreen : lastSignal.Signal == "SELL" ? Brushes.DarkRed : Brushes.DarkGoldenrod,
                    80);
                
                // Draw arrow on chart at the signal bar
                if (CurrentBar > 0)
                {
                    // Calculate bars ago from signal timestamp
                    int barsAgo = CurrentBar - Bars.GetBar(lastSignal.Timestamp);
                    if (barsAgo >= 0 && barsAgo < 250) // Only draw if within visible range
                    {
                        if (lastSignal.Signal == "BUY")
                        {
                            Draw.ArrowUp(this, "SignalArrow" + lastSignal.Timestamp.Ticks, false, 
                                barsAgo, Low[Math.Min(barsAgo, CurrentBar)] - TickSize * 5, Brushes.LimeGreen);
                            Draw.Text(this, "SignalText" + lastSignal.Timestamp.Ticks, "BUY", 
                                barsAgo, Low[Math.Min(barsAgo, CurrentBar)] - TickSize * 10, Brushes.LimeGreen);
                        }
                        else if (lastSignal.Signal == "SELL")
                        {
                            Draw.ArrowDown(this, "SignalArrow" + lastSignal.Timestamp.Ticks, false, 
                                barsAgo, High[Math.Min(barsAgo, CurrentBar)] + TickSize * 5, Brushes.Red);
                            Draw.Text(this, "SignalText" + lastSignal.Timestamp.Ticks, "SELL", 
                                barsAgo, High[Math.Min(barsAgo, CurrentBar)] + TickSize * 10, Brushes.Red);
                        }
                    }
                }
            }
            
            // Display signal history in bottom left
            if (tradingSignals.Count > 0)
            {
                string historyText = "=== RECENT SIGNALS ===\n";
                int count = 0;
                for (int i = tradingSignals.Count - 1; i >= 0 && count < 5; i--)
                {
                    var sig = tradingSignals[i];
                    if ((DateTime.Now - sig.Timestamp).TotalHours < 24) // Show last 24 hours
                    {
                        historyText += $"{sig.Timestamp:HH:mm} - {sig.Signal} (Conf: {sig.Confidence}) @ ${sig.EntryPrice:F2}\n";
                        count++;
                    }
                }
                
                if (count > 0)
                {
                    Draw.TextFixed(this, "SignalHistory", historyText,
                        TextPosition.BottomLeft,
                        Brushes.White,
                        new Gui.Tools.SimpleFont("Arial", 9),
                        Brushes.Black,
                        Brushes.DarkSlateGray,
                        60);
                }
            }
        }
        
        private void DisplayPatterns()
        {
            if (!ShowPatterns || ChartControl == null || ChartPanel == null) return;
            
            if (detectedPatterns.Count > 0)
            {
                string patternText = "=== PATTERNS DETECTED ===\n";
                
                // Get last 3 patterns manually (no TakeLast in older .NET)
                int startIndex = Math.Max(0, detectedPatterns.Count - 3);
                for (int i = startIndex; i < detectedPatterns.Count; i++)
                {
                    var pattern = detectedPatterns[i];
                    patternText += $"{pattern.PatternName} ({pattern.Status}) - Target: ${pattern.Target:F2}\n";
                }
                
                Draw.TextFixed(this, "Patterns", patternText,
                    TextPosition.BottomRight,
                    Brushes.Cyan,
                    new Gui.Tools.SimpleFont("Arial", 10),
                    Brushes.Black,
                    Brushes.Navy,
                    70);
            }
        }
        #endregion
        
        #region UI Methods
        private void OnChartKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Q && Keyboard.Modifiers == ModifierKeys.Control)
            {
                ShowChatWindow();
                e.Handled = true;
            }
        }
        
        private void ShowChatWindow()
        {
            if (chatWindow != null && chatWindow.IsVisible)
            {
                chatWindow.Focus();
                return;
            }
            
            ChartControl.Dispatcher.InvokeAsync(() =>
            {
                chatWindow = new Window
                {
                    Title = "AI Chart Analyzer Chat",
                    Width = 600,
                    Height = 400,
                    Owner = ChartControl.OwnerChart
                };
                
                var grid = new Grid();
                grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
                grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                
                // Chat history
                chatListBox = new ListBox
                {
                    Margin = new Thickness(5),
                    Background = Brushes.Black,
                    Foreground = Brushes.White
                };
                Grid.SetRow(chatListBox, 0);
                
                // Input panel
                var inputPanel = new DockPanel { Margin = new Thickness(5) };
                Grid.SetRow(inputPanel, 1);
                
                chatInputBox = new TextBox
                {
                    Margin = new Thickness(0, 0, 5, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                    Height = 60,
                    TextWrapping = TextWrapping.Wrap,
                    AcceptsReturn = true
                };
                
                sendButton = new Button
                {
                    Content = "Send",
                    Width = 80,
                    Height = 30,
                    IsDefault = true
                };
                sendButton.Click += SendButton_Click;
                
                DockPanel.SetDock(sendButton, Dock.Right);
                inputPanel.Children.Add(sendButton);
                inputPanel.Children.Add(chatInputBox);
                
                grid.Children.Add(chatListBox);
                grid.Children.Add(inputPanel);
                
                chatWindow.Content = grid;
                
                // Populate chat history
                UpdateChatDisplay();
                
                chatWindow.Closed += (s, args) => chatWindow = null;
                chatWindow.Show();
                chatInputBox.Focus();
            });
        }
        
        private void SendButton_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(chatInputBox.Text)) return;
            
            string userMessage = chatInputBox.Text.Trim();
            chatInputBox.Clear();
            
            ProcessUserPrompt(userMessage);
            UpdateChatDisplay();
        }
        
        private void UpdateChatDisplay()
        {
            if (chatListBox == null) return;
            
            chatListBox.Items.Clear();
            
            foreach (var msg in chatHistory)
            {
                var item = new ListBoxItem
                {
                    Content = $"[{msg.Timestamp:HH:mm}] {msg.Sender}: {msg.Message}",
                    Foreground = msg.Sender == "User" ? Brushes.LightBlue : 
                               msg.Sender == "AI" ? Brushes.LightGreen : 
                               Brushes.Yellow
                };
                chatListBox.Items.Add(item);
            }
            
            if (chatListBox.Items.Count > 0)
            {
                chatListBox.ScrollIntoView(chatListBox.Items[chatListBox.Items.Count - 1]);
            }
        }
        #endregion
    }
}

#region NinjaScript generated code. Neither change nor remove.

namespace NinjaTrader.NinjaScript.Indicators
{
	public partial class Indicator : NinjaTrader.Gui.NinjaScript.IndicatorRenderBase
	{
		private AIChartAnalyzerFinal[] cacheAIChartAnalyzerFinal;
		public AIChartAnalyzerFinal AIChartAnalyzerFinal(string apiKey, string aIModel, int provider, string customApiUrl, string customApiHeader, int analysisInterval, bool includeVolume, bool includeRSI, bool includeMacd, bool enableAutoAnalysis, string userPrompt, int maxChatHistory, bool showChatLog, bool useRealTimePrice, bool generateTradingSignals, bool enablePatternRecognition, bool multiTimeframeAnalysis, bool includeBollingerBands, bool includeStochastic, bool includeATR, bool detectSupportResistance, bool autoTrading, double riskPerTrade, int signalConfidenceThreshold, bool showTradingSignals, bool showPatterns)
		{
			return AIChartAnalyzerFinal(Input, apiKey, aIModel, provider, customApiUrl, customApiHeader, analysisInterval, includeVolume, includeRSI, includeMacd, enableAutoAnalysis, userPrompt, maxChatHistory, showChatLog, useRealTimePrice, generateTradingSignals, enablePatternRecognition, multiTimeframeAnalysis, includeBollingerBands, includeStochastic, includeATR, detectSupportResistance, autoTrading, riskPerTrade, signalConfidenceThreshold, showTradingSignals, showPatterns);
		}

		public AIChartAnalyzerFinal AIChartAnalyzerFinal(ISeries<double> input, string apiKey, string aIModel, int provider, string customApiUrl, string customApiHeader, int analysisInterval, bool includeVolume, bool includeRSI, bool includeMacd, bool enableAutoAnalysis, string userPrompt, int maxChatHistory, bool showChatLog, bool useRealTimePrice, bool generateTradingSignals, bool enablePatternRecognition, bool multiTimeframeAnalysis, bool includeBollingerBands, bool includeStochastic, bool includeATR, bool detectSupportResistance, bool autoTrading, double riskPerTrade, int signalConfidenceThreshold, bool showTradingSignals, bool showPatterns)
		{
			if (cacheAIChartAnalyzerFinal != null)
				for (int idx = 0; idx < cacheAIChartAnalyzerFinal.Length; idx++)
					if (cacheAIChartAnalyzerFinal[idx] != null && cacheAIChartAnalyzerFinal[idx].ApiKey == apiKey && cacheAIChartAnalyzerFinal[idx].AIModel == aIModel && cacheAIChartAnalyzerFinal[idx].Provider == provider && cacheAIChartAnalyzerFinal[idx].CustomApiUrl == customApiUrl && cacheAIChartAnalyzerFinal[idx].CustomApiHeader == customApiHeader && cacheAIChartAnalyzerFinal[idx].AnalysisInterval == analysisInterval && cacheAIChartAnalyzerFinal[idx].IncludeVolume == includeVolume && cacheAIChartAnalyzerFinal[idx].IncludeRSI == includeRSI && cacheAIChartAnalyzerFinal[idx].IncludeMacd == includeMacd && cacheAIChartAnalyzerFinal[idx].EnableAutoAnalysis == enableAutoAnalysis && cacheAIChartAnalyzerFinal[idx].UserPrompt == userPrompt && cacheAIChartAnalyzerFinal[idx].MaxChatHistory == maxChatHistory && cacheAIChartAnalyzerFinal[idx].ShowChatLog == showChatLog && cacheAIChartAnalyzerFinal[idx].UseRealTimePrice == useRealTimePrice && cacheAIChartAnalyzerFinal[idx].GenerateTradingSignals == generateTradingSignals && cacheAIChartAnalyzerFinal[idx].EnablePatternRecognition == enablePatternRecognition && cacheAIChartAnalyzerFinal[idx].MultiTimeframeAnalysis == multiTimeframeAnalysis && cacheAIChartAnalyzerFinal[idx].IncludeBollingerBands == includeBollingerBands && cacheAIChartAnalyzerFinal[idx].IncludeStochastic == includeStochastic && cacheAIChartAnalyzerFinal[idx].IncludeATR == includeATR && cacheAIChartAnalyzerFinal[idx].DetectSupportResistance == detectSupportResistance && cacheAIChartAnalyzerFinal[idx].AutoTrading == autoTrading && cacheAIChartAnalyzerFinal[idx].RiskPerTrade == riskPerTrade && cacheAIChartAnalyzerFinal[idx].SignalConfidenceThreshold == signalConfidenceThreshold && cacheAIChartAnalyzerFinal[idx].ShowTradingSignals == showTradingSignals && cacheAIChartAnalyzerFinal[idx].ShowPatterns == showPatterns && cacheAIChartAnalyzerFinal[idx].EqualsInput(input))
						return cacheAIChartAnalyzerFinal[idx];
			return CacheIndicator<AIChartAnalyzerFinal>(new AIChartAnalyzerFinal(){ ApiKey = apiKey, AIModel = aIModel, Provider = provider, CustomApiUrl = customApiUrl, CustomApiHeader = customApiHeader, AnalysisInterval = analysisInterval, IncludeVolume = includeVolume, IncludeRSI = includeRSI, IncludeMacd = includeMacd, EnableAutoAnalysis = enableAutoAnalysis, UserPrompt = userPrompt, MaxChatHistory = maxChatHistory, ShowChatLog = showChatLog, UseRealTimePrice = useRealTimePrice, GenerateTradingSignals = generateTradingSignals, EnablePatternRecognition = enablePatternRecognition, MultiTimeframeAnalysis = multiTimeframeAnalysis, IncludeBollingerBands = includeBollingerBands, IncludeStochastic = includeStochastic, IncludeATR = includeATR, DetectSupportResistance = detectSupportResistance, AutoTrading = autoTrading, RiskPerTrade = riskPerTrade, SignalConfidenceThreshold = signalConfidenceThreshold, ShowTradingSignals = showTradingSignals, ShowPatterns = showPatterns }, input, ref cacheAIChartAnalyzerFinal);
		}
	}
}

namespace NinjaTrader.NinjaScript.MarketAnalyzerColumns
{
	public partial class MarketAnalyzerColumn : MarketAnalyzerColumnBase
	{
		public Indicators.AIChartAnalyzerFinal AIChartAnalyzerFinal(string apiKey, string aIModel, int provider, string customApiUrl, string customApiHeader, int analysisInterval, bool includeVolume, bool includeRSI, bool includeMacd, bool enableAutoAnalysis, string userPrompt, int maxChatHistory, bool showChatLog, bool useRealTimePrice, bool generateTradingSignals, bool enablePatternRecognition, bool multiTimeframeAnalysis, bool includeBollingerBands, bool includeStochastic, bool includeATR, bool detectSupportResistance, bool autoTrading, double riskPerTrade, int signalConfidenceThreshold, bool showTradingSignals, bool showPatterns)
		{
			return indicator.AIChartAnalyzerFinal(Input, apiKey, aIModel, provider, customApiUrl, customApiHeader, analysisInterval, includeVolume, includeRSI, includeMacd, enableAutoAnalysis, userPrompt, maxChatHistory, showChatLog, useRealTimePrice, generateTradingSignals, enablePatternRecognition, multiTimeframeAnalysis, includeBollingerBands, includeStochastic, includeATR, detectSupportResistance, autoTrading, riskPerTrade, signalConfidenceThreshold, showTradingSignals, showPatterns);
		}

		public Indicators.AIChartAnalyzerFinal AIChartAnalyzerFinal(ISeries<double> input , string apiKey, string aIModel, int provider, string customApiUrl, string customApiHeader, int analysisInterval, bool includeVolume, bool includeRSI, bool includeMacd, bool enableAutoAnalysis, string userPrompt, int maxChatHistory, bool showChatLog, bool useRealTimePrice, bool generateTradingSignals, bool enablePatternRecognition, bool multiTimeframeAnalysis, bool includeBollingerBands, bool includeStochastic, bool includeATR, bool detectSupportResistance, bool autoTrading, double riskPerTrade, int signalConfidenceThreshold, bool showTradingSignals, bool showPatterns)
		{
			return indicator.AIChartAnalyzerFinal(input, apiKey, aIModel, provider, customApiUrl, customApiHeader, analysisInterval, includeVolume, includeRSI, includeMacd, enableAutoAnalysis, userPrompt, maxChatHistory, showChatLog, useRealTimePrice, generateTradingSignals, enablePatternRecognition, multiTimeframeAnalysis, includeBollingerBands, includeStochastic, includeATR, detectSupportResistance, autoTrading, riskPerTrade, signalConfidenceThreshold, showTradingSignals, showPatterns);
		}
	}
}

namespace NinjaTrader.NinjaScript.Strategies
{
	public partial class Strategy : NinjaTrader.Gui.NinjaScript.StrategyRenderBase
	{
		public Indicators.AIChartAnalyzerFinal AIChartAnalyzerFinal(string apiKey, string aIModel, int provider, string customApiUrl, string customApiHeader, int analysisInterval, bool includeVolume, bool includeRSI, bool includeMacd, bool enableAutoAnalysis, string userPrompt, int maxChatHistory, bool showChatLog, bool useRealTimePrice, bool generateTradingSignals, bool enablePatternRecognition, bool multiTimeframeAnalysis, bool includeBollingerBands, bool includeStochastic, bool includeATR, bool detectSupportResistance, bool autoTrading, double riskPerTrade, int signalConfidenceThreshold, bool showTradingSignals, bool showPatterns)
		{
			return indicator.AIChartAnalyzerFinal(Input, apiKey, aIModel, provider, customApiUrl, customApiHeader, analysisInterval, includeVolume, includeRSI, includeMacd, enableAutoAnalysis, userPrompt, maxChatHistory, showChatLog, useRealTimePrice, generateTradingSignals, enablePatternRecognition, multiTimeframeAnalysis, includeBollingerBands, includeStochastic, includeATR, detectSupportResistance, autoTrading, riskPerTrade, signalConfidenceThreshold, showTradingSignals, showPatterns);
		}

		public Indicators.AIChartAnalyzerFinal AIChartAnalyzerFinal(ISeries<double> input , string apiKey, string aIModel, int provider, string customApiUrl, string customApiHeader, int analysisInterval, bool includeVolume, bool includeRSI, bool includeMacd, bool enableAutoAnalysis, string userPrompt, int maxChatHistory, bool showChatLog, bool useRealTimePrice, bool generateTradingSignals, bool enablePatternRecognition, bool multiTimeframeAnalysis, bool includeBollingerBands, bool includeStochastic, bool includeATR, bool detectSupportResistance, bool autoTrading, double riskPerTrade, int signalConfidenceThreshold, bool showTradingSignals, bool showPatterns)
		{
			return indicator.AIChartAnalyzerFinal(input, apiKey, aIModel, provider, customApiUrl, customApiHeader, analysisInterval, includeVolume, includeRSI, includeMacd, enableAutoAnalysis, userPrompt, maxChatHistory, showChatLog, useRealTimePrice, generateTradingSignals, enablePatternRecognition, multiTimeframeAnalysis, includeBollingerBands, includeStochastic, includeATR, detectSupportResistance, autoTrading, riskPerTrade, signalConfidenceThreshold, showTradingSignals, showPatterns);
		}
	}
}

#endregion
