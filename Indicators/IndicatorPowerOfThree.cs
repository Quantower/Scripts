// Copyright QUANTOWER LLC. © 2017-2023. All rights reserved.

using CommandLine;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TradingPlatform.BusinessLayer;
using TradingPlatform.BusinessLayer.Chart;
using TradingPlatform.BusinessLayer.Utils;


namespace IndicatorPowerOfThree
{

    public class IndicatorPowerOfThree : Indicator
    {
        private Period tfPeriod = Period.DAY1;
        private bool useTFPeriod = true;
        private int barsPeriod = 20;
        private int barsCount = 1;
        private int offset = 0;
        private int barInterval = 0;
        private bool useCustomBarWidth = false;
        private int customBarWidth = 10;

        public NewBarOnSessionBoundaryType IsResetOnSessionBoundaryEnabled
        {
            get => this.isResetOnSessionBoundaryEnabled;
            set
            {
                if (this.isResetOnSessionBoundaryEnabled == value)
                    return;

                this.isResetOnSessionBoundaryEnabled = value;
            }
        }
        private NewBarOnSessionBoundaryType isResetOnSessionBoundaryEnabled;
        public Color decreasingCandleColor
        {
            get => this.decreasingCandleBrush.Color;
            set => this.decreasingCandleBrush.Color = value;
        }
        private readonly SolidBrush decreasingCandleBrush;
        public Color growingCandleColor
        {
            get => this.growingCandleBrush.Color;
            set => this.growingCandleBrush.Color = value;
        }
        private readonly SolidBrush growingCandleBrush;
        public Color dojiCandleColor
        {
            get => this.dojiCandleBrush.Color;
            set => this.dojiCandleBrush.Color = value;
        }
        private readonly SolidBrush dojiCandleBrush;
        private bool drawBorder = true;
        private int borderWidth = 1;
        public Color decreasingBorderColor
        {
            get => this.decreasingBorderPen.Color;
            set => this.decreasingBorderPen.Color = value;
        }
        private readonly Pen decreasingBorderPen;
        public Color growingBorderColor
        {
            get => this.growingBorderPen.Color;
            set => this.growingBorderPen.Color = value;
        }
        private readonly Pen growingBorderPen;
        public Color dojiBorderColor
        {
            get => this.dojiBorderPen.Color;
            set => this.dojiBorderPen.Color = value;
        }
        private readonly Pen dojiBorderPen;
        private int wick = 1;
        public Color decreasingWickColor
        {
            get => this.decreasingWickPen.Color;
            set => this.decreasingWickPen.Color = value;
        }
        private readonly Pen decreasingWickPen;
        public Color growingWickColor
        {
            get => this.growingWickPen.Color;
            set => this.growingWickPen.Color = value;
        }
        private readonly Pen growingWickPen;
        public Color dojiWickColor
        {
            get => this.dojiWickPen.Color;
            set => this.dojiWickPen.Color = value;
        }
        private readonly Pen dojiWickPen;
        private LineOptions _openLevelLineOptions;
        public LineOptions OpenLevelLineOptions
        {
            get => this._openLevelLineOptions;
            set
            {
                this._openLevelLineOptions = value;
                this.openLevelLinePen.Color = value.Color;
                this.openLevelLinePen.Width = value.Width;
                this.openLevelLinePen.DashStyle = (DashStyle)value.LineStyle;
            }
        }
        private readonly Pen openLevelLinePen;
        private LineOptions _lowLevelLineOptions;
        public LineOptions LowLevelLineOptions
        {
            get => this._lowLevelLineOptions;
            set
            {
                this._lowLevelLineOptions = value;
                this.lowLevelLinePen.Color = value.Color;
                this.lowLevelLinePen.Width = value.Width;
                this.lowLevelLinePen.DashStyle = (DashStyle)value.LineStyle;
            }
        }
        private readonly Pen lowLevelLinePen;
        private LineOptions _highLevelLineOptions;
        public LineOptions HighLevelLineOptions
        {
            get => this._highLevelLineOptions;
            set
            {
                this._highLevelLineOptions = value;
                this.highLevelLinePen.Color = value.Color;
                this.highLevelLinePen.Width = value.Width;
                this.highLevelLinePen.DashStyle = (DashStyle)value.LineStyle;
            }
        }
        private readonly Pen highLevelLinePen;
        private Color labelColor;

        private bool showLabel = false;
        private Font labelFont;
        private HorizontalPosition horizontalPosition = HorizontalPosition.Right;
        private bool showLevelLine = false;

        private bool tfDataLoaded = false;
        private bool needRedownload = false;
        private HistoricalData tfData;
        private IndicatorState state;
        private Task loadingTask;
        private CancellationTokenSource cancellationSource;
        private IndicatorState State
        {
            get => this.state;
            set
            {
                this.state = value;

            }
        }
        public IndicatorPowerOfThree()
            : base()
        {
            this.Name = "Power of Three";
            this.SeparateWindow = false;
            this.Folder = "Trend";
            this.growingCandleBrush = new SolidBrush(Color.FromArgb(85, Color.DarkGreen));
            this.decreasingCandleBrush = new SolidBrush(Color.FromArgb(85, Color.IndianRed));
            this.dojiCandleBrush = new SolidBrush(Color.FromArgb(85, Color.Gray));
            this.growingBorderPen = new Pen(Color.FromArgb(255, Color.DarkGreen));
            this.decreasingBorderPen = new Pen(Color.FromArgb(255, Color.IndianRed));
            this.dojiBorderPen = new Pen(Color.FromArgb(255, Color.Gray));
            this.growingWickPen = new Pen(Color.FromArgb(255, Color.DarkGreen));
            this.decreasingWickPen = new Pen(Color.FromArgb(255, Color.IndianRed));
            this.dojiWickPen = new Pen(Color.FromArgb(255, Color.Gray));
            this.labelColor = Color.White;
            this.labelFont = new Font("Tahoma", 8);
            this._openLevelLineOptions = new LineOptions();
            this._highLevelLineOptions = new LineOptions();
            this._lowLevelLineOptions = new LineOptions();
            this.lowLevelLinePen = new Pen(Color.White);
            this.highLevelLinePen = new Pen(Color.White);
            this.openLevelLinePen = new Pen(Color.White);
            this.OpenLevelLineOptions.Color = this.LowLevelLineOptions.Color = this.HighLevelLineOptions.Color = Color.White;
            this.OpenLevelLineOptions.Width = this.LowLevelLineOptions.Width = this.HighLevelLineOptions.Width = 1;
            this.OpenLevelLineOptions.LineStyle = this.LowLevelLineOptions.LineStyle = this.HighLevelLineOptions.LineStyle = LineStyle.Dash;
            this.OpenLevelLineOptions.WithCheckBox = this.LowLevelLineOptions.WithCheckBox = this.HighLevelLineOptions.WithCheckBox = true;
            this.OpenLevelLineOptions.Enabled = this.LowLevelLineOptions.Enabled = this.HighLevelLineOptions.Enabled = false;
        }
        protected override void OnInit()
        {
            base.OnInit();
            this.AbortPreviousTask();
            if (this.useTFPeriod && !this.tfDataLoaded)
            {
                var token = this.cancellationSource.Token;
                this.loadingTask = Task.Factory.StartNew(() => HistoryDownload(this.cancellationSource.Token));
            }
        }
        protected override void OnUpdate(UpdateArgs args)
        {
        }
        public override void OnPaintChart(PaintChartEventArgs args)
        {
            base.OnPaintChart(args);

            if (this.CurrentChart == null || this.HistoricalData == null)
                return;

            var gr = args.Graphics;
            var currWindow = this.CurrentChart.Windows[args.WindowIndex];
            RectangleF prevClipRectangle = gr.ClipBounds;
            gr.SetClip(args.Rectangle);
            switch (this.State)
            {
                case IndicatorState.Loading:
                    gr.DrawString("Downloading historical data", new Font("Tahoma", 20), Brushes.Red, 20, 50);
                    return;
                case IndicatorState.NoData:
                    gr.DrawString("No downloaded historical data", new Font("Tahoma", 20), Brushes.Red, 20, 50);
                    return;
                default:
                    break;
            }
            try
            {
                // bar width correction logic
                int barWidth = this.CurrentChart.BarsWidth;
                int barLeftOffset = 0;
                if (barWidth > 5)
                {
                    if (barWidth % 2 == 1)
                    {
                        barLeftOffset = 1;
                        barWidth -= 2;
                    }
                    else
                    {
                        barWidth -= 1;
                    }
                }
                RectangleF candleBody = new RectangleF();
                PointF shadowTop = new PointF();
                PointF shadowBottom = new PointF();
                SolidBrush currBodyBrush = new SolidBrush(Color.White);
                Pen currBodyPen = new Pen(currBodyBrush);
                Pen currWickPen = new Pen(currBodyBrush);
                candleBody.X = (float)currWindow.CoordinatesConverter.GetChartX(this.HistoricalData[0].TimeLeft) + this.offset + barLeftOffset + 1 + barWidth;
                candleBody.Width = this.useCustomBarWidth ? this.customBarWidth : barWidth;
                shadowTop.X = candleBody.X + candleBody.Width / 2;
                shadowBottom.X = shadowTop.X;
                HistoryItemBar resultBar = new HistoryItemBar();
                for (int i = this.barsCount-1; i >= 0; i--)
                {
                    if (i >= this.tfData.Count)
                        continue;
                    resultBar = this.GetResultBar(i);
                    if (resultBar ==  null)
                        continue;
                    shadowTop.Y = (float)currWindow.CoordinatesConverter.GetChartY(resultBar.High);
                    shadowBottom.Y = (float)currWindow.CoordinatesConverter.GetChartY(resultBar.Low);
                    if (resultBar.Close == resultBar.Open)
                    {
                        candleBody.Height = 1;
                        currBodyBrush = this.dojiCandleBrush;
                        currBodyPen = this.dojiBorderPen;
                        currWickPen = this.dojiWickPen;
                        candleBody.Y = (float)currWindow.CoordinatesConverter.GetChartY(resultBar.Close);
                    }
                    else
                    {
                        candleBody.Y = resultBar.Close > resultBar.Open ? (float)currWindow.CoordinatesConverter.GetChartY(resultBar.Close) : (float)currWindow.CoordinatesConverter.GetChartY(resultBar.Open);
                        currBodyBrush = resultBar.Close > resultBar.Open ? this.growingCandleBrush : this.decreasingCandleBrush;
                        currBodyPen = resultBar.Close > resultBar.Open ? this.growingBorderPen : this.decreasingBorderPen;
                        currWickPen = resultBar.Close > resultBar.Open ? this.growingWickPen : this.decreasingWickPen;
                        candleBody.Height = Math.Abs((float)currWindow.CoordinatesConverter.GetChartY(resultBar.Close) - (float)currWindow.CoordinatesConverter.GetChartY(resultBar.Open));
                    }
                    gr.FillRectangle(currBodyBrush, candleBody);
                    if (this.drawBorder)
                        gr.DrawRectangle(currBodyPen, candleBody);
                    else
                        currBodyPen = new Pen(currBodyBrush.Color, this.borderWidth);
                    gr.DrawLine(currWickPen, shadowTop, new PointF(shadowTop.X, candleBody.Y));
                    gr.DrawLine(currWickPen, shadowBottom, new PointF(shadowBottom.X, candleBody.Y + candleBody.Height));
                    candleBody.X += barLeftOffset*2 + candleBody.Width + currBodyPen.Width + this.barInterval;
                    shadowTop.X += barLeftOffset*2 + candleBody.Width + currBodyPen.Width + this.barInterval;
                    shadowBottom.X += barLeftOffset*2 + candleBody.Width + currBodyPen.Width + this.barInterval;
                }

                if (this.showLabel)
                {
                    Brush labelBrush = new SolidBrush(this.labelColor);
                    PointF labelPoint = new PointF();
                    labelPoint = this.GetLabelCoordinates(candleBody, resultBar.High, false, currWindow, gr);
                    gr.DrawString("H:" + resultBar.High, this.labelFont, labelBrush, labelPoint);
                    labelPoint = this.GetLabelCoordinates(candleBody, resultBar.Low, false, currWindow, gr);
                    gr.DrawString("L:" + resultBar.Low, this.labelFont, labelBrush, labelPoint);
                    labelPoint = this.GetLabelCoordinates(candleBody, resultBar.Close, true, currWindow, gr);
                    gr.DrawString("C:" + resultBar.Close, this.labelFont, labelBrush, labelPoint);
                    labelPoint = this.GetLabelCoordinates(candleBody, resultBar.Open, true, currWindow, gr);
                    gr.DrawString("O:" + resultBar.Open, this.labelFont, labelBrush, labelPoint);
                }
                if (this.showLevelLine)
                {

                    if (this.OpenLevelLineOptions.Enabled)
                    {
                        PointF endOpenLine = new PointF(shadowTop.X - barWidth/2, (float)currWindow.CoordinatesConverter.GetChartY(resultBar.Open));
                        PointF startOpenLine = this.GetStartLineCoordinates(resultBar.Open, PriceType.Open, currWindow.CoordinatesConverter);
                        gr.DrawLine(this.openLevelLinePen, startOpenLine, endOpenLine);

                    }
                    if (this.HighLevelLineOptions.Enabled)
                    {
                        PointF endHighLine = new PointF(shadowTop.X - barWidth / 2, (float)currWindow.CoordinatesConverter.GetChartY(resultBar.High));
                        PointF startHighLine = this.GetStartLineCoordinates(resultBar.High, PriceType.High, currWindow.CoordinatesConverter);
                        gr.DrawLine(this.highLevelLinePen, startHighLine, endHighLine);
                    }
                    if (this.LowLevelLineOptions.Enabled)
                    {
                        PointF endLowLine = new PointF(shadowTop.X - barWidth / 2, (float)currWindow.CoordinatesConverter.GetChartY(resultBar.Low));
                        PointF startLowLine = this.GetStartLineCoordinates(resultBar.Low, PriceType.Low, currWindow.CoordinatesConverter);
                        gr.DrawLine(this.lowLevelLinePen, startLowLine, endLowLine);
                    }
                }
            }
            finally
            {
                gr.SetClip(prevClipRectangle);
            }
        }
        private HistoryItemBar GetResultBar(int currBarIndex)
        {
            HistoryItemBar resultBar = new HistoryItemBar();

            if (this.useTFPeriod)
            {
                if (this.tfData == null || this.tfData.Count == 0)
                    return null;
                if (this.tfPeriod != Period.TICK1)
                {
                    HistoryItemBar lastTFBar = (HistoryItemBar)this.tfData[currBarIndex, SeekOriginHistory.End];
                    resultBar.High = lastTFBar.High;
                    resultBar.Low = lastTFBar.Low;
                    resultBar.Close = lastTFBar.Close;
                    resultBar.Open = lastTFBar.Open;
                }
                else
                {
                    HistoryItemLast lastTick = (HistoryItemLast)this.tfData[currBarIndex, SeekOriginHistory.Begin];
                    resultBar.High = lastTick.Price;
                    resultBar.Low = lastTick.Price;
                    resultBar.Close = lastTick.Price;
                    resultBar.Open = lastTick.Price;
                }
            }
            else
            {
                int startIndex = (this.barsCount - currBarIndex - 1) * this.barsPeriod;
                int finalIndex = startIndex + this.barsPeriod - 1;
                if (this.Count <= startIndex)
                    return null;
                if (finalIndex >= this.Count)
                    finalIndex = this.Count - 1;
                resultBar.High = this.High(finalIndex);
                resultBar.Close = this.Close(startIndex);
                resultBar.Low = this.Low(finalIndex);
                resultBar.Open = this.Open(finalIndex);
                for (int i = 0; i < this.barsPeriod - 1; i++)
                {
                    if (startIndex + i >= this.Count)
                        break;
                    if (this.High(startIndex+i) >= resultBar.High)
                        resultBar.High = this.High(startIndex+i);
                    if (this.Low(startIndex+i) <= resultBar.Low)
                        resultBar.Low = this.Low(startIndex+i);
                }
            }
            return resultBar;
        }
        private PointF GetStartLineCoordinates(double price, PriceType priceType, IChartWindowCoordinatesConverter converter)
        {
            int leftIndex = 0;
            if (this.useTFPeriod)
                leftIndex = (int)converter.GetBarIndex(this.tfData[0].TimeLeft);
            else
                leftIndex = this.HistoricalData.Count - 1 - this.barsPeriod;
            if (leftIndex < 0)
                leftIndex = 0;
            float X = 0;
            for (int i = this.HistoricalData.Count - 1; i >= leftIndex; i--)
            {
                var currBar = (HistoryItemBar)this.HistoricalData[i, SeekOriginHistory.Begin];
                double currPrice = priceType == PriceType.Open ? currBar.Open :
                    priceType == PriceType.High ? currBar.High :
                    currBar.Low;
                if ((currPrice <= price && priceType == PriceType.Low) || (currPrice >= price && priceType == PriceType.High) || (currPrice == price && priceType == PriceType.Open))
                    X = (float)converter.GetChartX(this.HistoricalData[i, SeekOriginHistory.Begin].TimeLeft) + this.CurrentChart.BarsWidth/2;
            }
            return new PointF(X, (float)converter.GetChartY(price));
        }
        private PointF GetLabelCoordinates(RectangleF candleBody, double price, bool isBody, IChartWindow currWindow, Graphics gr)
        {
            float labelY = 0;
            float labelX = 0;
            labelY = (float)currWindow.CoordinatesConverter.GetChartY(price);
            int multiplier = 1;
            float stringHeight = gr.MeasureString(price.ToString(), this.labelFont).Height;
            if (isBody)
                multiplier = 2;
            if (labelY < 0)
                labelY = 0 + stringHeight * (multiplier - 1);
            if (labelY > currWindow.ClientRectangle.Height)
                labelY = currWindow.ClientRectangle.Height-stringHeight*multiplier;
            labelX = this.horizontalPosition == HorizontalPosition.Right ? candleBody.X + (float)candleBody.Width : candleBody.X - gr.MeasureString("M:" + price, this.labelFont).Width;
            return new PointF(labelX, labelY);
        }
        public override IList<SettingItem> Settings
        {
            get
            {
                var settings = base.Settings;
                SettingItemSeparatorGroup calculatingGroup = new SettingItemSeparatorGroup("Indicator Calculation Settings", 1);
                SettingItemSeparatorGroup barDrawingGroup = new SettingItemSeparatorGroup("Candle Drawing Settings", 2);
                settings.Add(new SettingItemInteger("offset", this.offset)
                {
                    Text = "Drawing Offset",
                    SortIndex = 1,
                    SeparatorGroup = barDrawingGroup,
                    Dimension = "px",
                });
                settings.Add(new SettingItemInteger("barInterval", this.barInterval)
                {
                    Text = "Bar Interval",
                    SortIndex = 1,
                    SeparatorGroup = barDrawingGroup,
                    Dimension = "px",
                    Minimum = 0,
                });
                settings.Add(new SettingItemBoolean("useCustomBarWidth", this.useCustomBarWidth)
                {
                    Text = "Custom Bar Width",
                    SortIndex = 1,
                    SeparatorGroup = barDrawingGroup,
                });
                SettingItemRelationVisibility customWidth = new SettingItemRelationVisibility("useCustomBarWidth", true);
                settings.Add(new SettingItemInteger("customBarWidth", this.customBarWidth)
                {
                    Text = "Bar Width",
                    SortIndex = 1,
                    Minimum = 2,
                    Relation = customWidth,
                    SeparatorGroup = barDrawingGroup,
                });
                settings.Add(new SettingItemInteger("barsCount", this.barsCount)
                {
                    Text = "Bars Count",
                    SortIndex = 1,
                    Minimum = 1,
                    SeparatorGroup = calculatingGroup,
                });
                settings.Add(new SettingItemBoolean("useTFPeriod", this.useTFPeriod)
                {
                    Text = "Use Specified Time Frame",
                    SortIndex = 1,
                    SeparatorGroup = calculatingGroup,
                });

                SettingItemRelationVisibility tfPeriodRelation = new SettingItemRelationVisibility("useTFPeriod", true);
                SettingItemRelationVisibility notTFPeriodRelation = new SettingItemRelationVisibility("useTFPeriod", false);
                settings.Add(new SettingItemInteger("barsPeriod", this.barsPeriod)
                {
                    Text = "Period",
                    SortIndex = 1,
                    Minimum = 2,
                    Relation = notTFPeriodRelation,
                    SeparatorGroup = calculatingGroup,
                });
                settings.Add(new SettingItemPeriod("tfPeriod", this.tfPeriod)
                {
                    Text = "Period",
                    SortIndex = 1,
                    Relation = tfPeriodRelation,
                    SeparatorGroup = calculatingGroup,
                });

                var newBarOnSessionBoundaryTypeItems = new List<SelectItem> {
                    new SelectItem(loc._("Disabled"), (int)NewBarOnSessionBoundaryType.Disabled),
                    new SelectItem(loc._("Only intraday"), (int)NewBarOnSessionBoundaryType.OnlyIntraday),
                    new SelectItem(loc._("All bars"), (int)NewBarOnSessionBoundaryType.AllBars)
                };
                settings.Add(new SettingItemSelectorLocalized("NewBarOnSessionBoundaryType", newBarOnSessionBoundaryTypeItems.FirstOrDefault(i => (int)i.Value == (int)this.IsResetOnSessionBoundaryEnabled) ?? newBarOnSessionBoundaryTypeItems.First(), newBarOnSessionBoundaryTypeItems, 120)
                {
                    Text = loc._("New bar on session boundary"),
                    ValueChangingBehavior = SettingItemValueChangingBehavior.WithConfirmation,
                    SeparatorGroup = calculatingGroup,
                    SortIndex = 1,
                });
                settings.Add(new SettingItemColor("decreasingCandleColor", this.decreasingCandleColor)
                {
                    Text = "Down Color",
                    SortIndex = 2,
                    SeparatorGroup = barDrawingGroup,
                });
                settings.Add(new SettingItemColor("growingCandleColor", this.growingCandleColor)
                {
                    Text = "Up Color",
                    SortIndex = 2,
                    SeparatorGroup = barDrawingGroup,
                });
                settings.Add(new SettingItemColor("dojiCandleColor", this.dojiCandleColor)
                {
                    Text = "Doji Color",
                    SortIndex = 2,
                    SeparatorGroup = barDrawingGroup,
                });
                settings.Add(new SettingItemColor("decreasingWickColor", this.decreasingWickColor)
                {
                    Text = "Down Wick Color",
                    SortIndex = 2,
                    SeparatorGroup = barDrawingGroup,
                });
                settings.Add(new SettingItemColor("growingWickColor", this.growingWickColor)
                {
                    Text = "Up Wick Color",
                    SortIndex = 2,
                    SeparatorGroup = barDrawingGroup,
                });
                settings.Add(new SettingItemColor("dojiWickColor", this.dojiWickColor)
                {
                    Text = "Doji Wick Color",
                    SortIndex = 2,
                    SeparatorGroup = barDrawingGroup,
                });
                settings.Add(new SettingItemBoolean("drawBorder", this.drawBorder)
                {
                    Text = "Draw Border",
                    SortIndex = 3,
                    SeparatorGroup = barDrawingGroup,
                });
                SettingItemRelationVisibility borderRelation = new SettingItemRelationVisibility("drawBorder", true);
                settings.Add(new SettingItemInteger("borderWidth", this.borderWidth)
                {
                    Text = "Border Width",
                    SortIndex = 3,
                    Minimum = 1,
                    Relation = borderRelation,
                    SeparatorGroup = barDrawingGroup,
                });
                settings.Add(new SettingItemColor("decreasingBorderColor", this.decreasingBorderColor)
                {
                    Text = "Down Border Color",
                    SortIndex = 3,
                    Relation = borderRelation,
                    SeparatorGroup = barDrawingGroup,
                });
                settings.Add(new SettingItemColor("growingBorderColor", this.growingBorderColor)
                {
                    Text = "Up Border Color",
                    SortIndex = 3,
                    Relation = borderRelation,
                    SeparatorGroup = barDrawingGroup,
                });
                settings.Add(new SettingItemColor("dojiBorderColor", this.dojiBorderColor)
                {
                    Text = "Doji Border Color",
                    SortIndex = 3,
                    Relation = borderRelation,
                    SeparatorGroup = barDrawingGroup,
                });
                SettingItemSeparatorGroup labelDrawingGroup = new SettingItemSeparatorGroup("Label Drawing Settings", 3);
                settings.Add(new SettingItemBoolean("showLabel", this.showLabel)
                {
                    Text = "Show Label",
                    SortIndex = 4,
                    SeparatorGroup = labelDrawingGroup,
                });
                SettingItemRelationVisibility visibleRelationLabel = new SettingItemRelationVisibility("showLabel", true);
                settings.Add(new SettingItemFont("Font", this.labelFont)
                {
                    Text = "Font",
                    SortIndex = 4,
                    Relation = visibleRelationLabel,
                    SeparatorGroup = labelDrawingGroup,
                });
                settings.Add(new SettingItemColor("labelColor", this.labelColor)
                {
                    Text = "Label Color",
                    SortIndex = 4,
                    Relation = visibleRelationLabel,
                    SeparatorGroup = labelDrawingGroup,
                });
                settings.Add(new SettingItemSelectorLocalized("HorizontalPosition", this.horizontalPosition, new List<SelectItem> { new SelectItem("Right", HorizontalPosition.Right), new SelectItem("Left", HorizontalPosition.Left) })
                {
                    Text = "Label position",
                    Relation = visibleRelationLabel,
                    SortIndex = 4,
                    SeparatorGroup = labelDrawingGroup,
                });
                SettingItemSeparatorGroup levelLinesDrawingGroup = new SettingItemSeparatorGroup("Level Lines Drawing Settings", 4);
                settings.Add(new SettingItemBoolean("showLevelLine", this.showLevelLine)
                {
                    Text = "Show Level Lines",
                    SortIndex = 5,
                    SeparatorGroup = levelLinesDrawingGroup,
                });
                SettingItemRelationVisibility visibleRelationLevelLine = new SettingItemRelationVisibility("showLevelLine", true);
                SettingItemRelationVisibility visibleRelationLevels = new SettingItemRelationVisibility("showLevelLine", true);
                settings.Add(new SettingItemLineOptions("openLevelLineOptions", this._openLevelLineOptions)
                {
                    Text = "Open level line",
                    SortIndex = 5,
                    ExcludedStyles = new LineStyle[] { LineStyle.Histogramm, LineStyle.Points },
                    UseEnabilityToggler = true,
                    Relation = visibleRelationLevelLine,
                    SeparatorGroup = levelLinesDrawingGroup,
                });
                settings.Add(new SettingItemLineOptions("lowLevelLineOptions", this._lowLevelLineOptions)
                {
                    Text = "Low level line",
                    SortIndex = 6,
                    ExcludedStyles = new LineStyle[] { LineStyle.Histogramm, LineStyle.Points },
                    UseEnabilityToggler = true,
                    Relation = visibleRelationLevelLine,
                    SeparatorGroup = levelLinesDrawingGroup,
                });
                settings.Add(new SettingItemLineOptions("highLevelLineOptions", this._highLevelLineOptions)
                {
                    Text = "High level line",
                    SortIndex = 7,
                    ExcludedStyles = new LineStyle[] { LineStyle.Histogramm, LineStyle.Points },
                    UseEnabilityToggler = true,
                    Relation = visibleRelationLevelLine,
                    SeparatorGroup = levelLinesDrawingGroup,
                });
                settings.Add(new SettingItemLineOptions("highLevelLineOptions", this._highLevelLineOptions)
                {
                    Text = "High level line",
                    SortIndex = 7,
                    ExcludedStyles = new LineStyle[] { LineStyle.Histogramm, LineStyle.Points },
                    UseEnabilityToggler = true,
                    Relation = visibleRelationLevelLine,
                    SeparatorGroup = levelLinesDrawingGroup,
                });
                return settings;
            }
            set
            {
                this.needRedownload = false;
                base.Settings = value;
                if (value.TryGetValue("barsPeriod", out int barsPeriod))
                    this.barsPeriod = barsPeriod;
                if (value.TryGetValue("barsCount", out int barsCount))
                {
                    this.barsCount = barsCount;
                    this.needRedownload = true;
                }
                if (value.TryGetValue("offset", out int offset))
                    this.offset = offset;
                if (value.TryGetValue("barInterval", out int barInterval))
                    this.barInterval = barInterval;
                if (value.TryGetValue("useCustomBarWidth", out bool useCustomBarWidth))
                    this.useCustomBarWidth = useCustomBarWidth;
                if (value.TryGetValue("customBarWidth", out int customBarWidth))
                    this.customBarWidth = customBarWidth;
                if (value.TryGetValue("tfPeriod", out Period tfPeriod))
                {
                    this.tfPeriod = tfPeriod;
                    this.needRedownload = true;
                }

                if (value.TryGetValue("NewBarOnSessionBoundaryType", out NewBarOnSessionBoundaryType boundaryType))
                {
                    this.IsResetOnSessionBoundaryEnabled = boundaryType;
                    this.needRedownload = true;
                }
                if (value.TryGetValue("useTFPeriod", out bool useTFPeriod))
                    this.useTFPeriod = useTFPeriod;
                if (value.TryGetValue("decreasingCandleColor", out Color decreasingCandleColor))
                    this.decreasingCandleColor = decreasingCandleColor;
                if (value.TryGetValue("growingCandleColor", out Color growingCandleColor))
                    this.growingCandleColor = growingCandleColor;
                if (value.TryGetValue("dojiCandleColor", out Color dojiCandleColor))
                    this.dojiCandleColor = dojiCandleColor;
                if (value.TryGetValue("drawBorder", out bool drawBorder))
                    this.drawBorder = drawBorder;
                if (value.TryGetValue("borderWidth", out int borderWidth))
                {
                    this.borderWidth = borderWidth;
                    this.growingBorderPen.Width = borderWidth;
                    this.decreasingBorderPen.Width = borderWidth;
                    this.dojiBorderPen.Width = borderWidth;
                }
                if (value.TryGetValue("decreasingBorderColor", out Color decreasingBorderColor))
                    this.decreasingBorderColor = decreasingBorderColor;
                if (value.TryGetValue("growingBorderColor", out Color growingBorderColor))
                    this.growingBorderColor = growingBorderColor;
                if (value.TryGetValue("dojiBorderColor", out Color dojiBorderColor))
                    this.dojiBorderColor = dojiBorderColor;
                if (value.TryGetValue("decreasingWickColor", out Color decreasingWickColor))
                    this.decreasingWickColor = decreasingWickColor;
                if (value.TryGetValue("growingWickColor", out Color growingWickColor))
                    this.growingWickColor = growingWickColor;
                if (value.TryGetValue("dojiWickColor", out Color dojiWickColor))
                    this.dojiWickColor = dojiWickColor;
                if (value.TryGetValue("showLabel", out bool showLabel))
                    this.showLabel = showLabel;
                if (value.TryGetValue("Font", out Font labelFont))
                    this.labelFont = labelFont;
                if (value.TryGetValue("HorizontalPosition", out HorizontalPosition HorizontalPosition))
                    this.horizontalPosition = HorizontalPosition;
                if (value.TryGetValue("showLevelLine", out bool showLevelLine))
                    this.showLevelLine = showLevelLine;
                if (value.TryGetValue("openLevelLineOptions", out LineOptions openLevelLineOptions))
                    this.OpenLevelLineOptions = openLevelLineOptions;
                if (value.TryGetValue("lowLevelLineOptions", out LineOptions lowLevelLineOptions))
                    this.LowLevelLineOptions = lowLevelLineOptions;
                if (value.TryGetValue("highLevelLineOptions", out LineOptions highLevelLineOptions))
                    this.HighLevelLineOptions = highLevelLineOptions;
                if (value.TryGetValue("labelColor", out Color labelColor))
                    this.labelColor = labelColor;
                if (this.needRedownload && this.useTFPeriod)
                {
                    this.AbortPreviousTask();
                    this.loadingTask = Task.Factory.StartNew(() => HistoryDownload(this.cancellationSource.Token));
                }
            }
        }
        protected override void OnClear()
        {
            base.OnClear();
            this.AbortPreviousTask();
        }

        private void AbortPreviousTask()
        {
            if (this.tfData != null)
                this.tfData.Dispose();

            if (this.cancellationSource != null)
                this.cancellationSource.Cancel();

            this.cancellationSource = new CancellationTokenSource();
        }

        private bool IsValidLoadedHistory(HistoricalData history)
        {
            if (history == null || history.Count == 0)
                return false;
            return true;
        }
        private void HistoryDownload(CancellationToken token)
        {
            this.State = IndicatorState.Loading;
            var fromTime = DateTime.UtcNow;

            var prevHistoryCount = -1;

            var needReload = true;
            while (needReload)
            {
                needReload = false;
                fromTime -= this.tfPeriod.Duration * this.barsCount*2;
                if (token.IsCancellationRequested)
                    return;
                if (this.Symbol == null)
                    continue;
                HistoryAggregation aggregation;
                if (this.tfPeriod.BasePeriod == BasePeriod.Tick)
                {
                    if (this.tfPeriod.PeriodMultiplier == 1)
                        aggregation = new HistoryAggregationTick(this.Symbol.HistoryType);
                    else
                        aggregation = new HistoryAggregationTickBars(this.tfPeriod.PeriodMultiplier, this.Symbol.HistoryType);
                }
                else
                    aggregation = new HistoryAggregationTime(this.tfPeriod, this.Symbol.HistoryType);
                this.tfData = this.Symbol.GetHistory(new HistoryRequestParameters()
                {
                    Symbol = this.Symbol,
                    FromTime = fromTime,
                    CancellationToken = this.cancellationSource.Token,
                    Aggregation = aggregation,
                    NewBarOnSessionBoundaryType = this.isResetOnSessionBoundaryEnabled,
                    SessionsContainer = this.HistoricalData.Aggregation.SessionsContainer,
                    ExcludeOutOfSession = false
                });
                if (token.IsCancellationRequested || prevHistoryCount == this.tfData.Count)
                {
                    this.State = IndicatorState.NoData;
                }
                else if (this.IsValidLoadedHistory(this.tfData))
                    this.State = IndicatorState.Ready;
                else
                {
                    prevHistoryCount = this.tfData.Count;
                    needReload = true;
                    this.tfData.Dispose();
                }
            }
        }
        internal enum HorizontalPosition
        {
            Right,
            Left
        }

        public enum IndicatorState
        {
            Ready,
            Loading,
            NoData,
            IncorrectPeriod,
            OneTickNotAllowed
        }
    }
}