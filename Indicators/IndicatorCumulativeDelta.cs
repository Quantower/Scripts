// Copyright QUANTOWER LLC. © 2017-2024. All rights reserved.

using BarsDataIndicators.Utils;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TradingPlatform.BusinessLayer;
using TradingPlatform.BusinessLayer.Utils;
using TradingPlatform.BusinessLayer.Utils.IntervalGeneration;

namespace BarsDataIndicators;

public class IndicatorCumulativeDelta : IndicatorCandleDrawBase, IVolumeAnalysisIndicator, ISessionObserverIndicator
{
    #region Consts

    private const string BY_VOLUME_TYPE = "By volume";
    private const string BY_TRADES_TYPE = "By trades";

    private const string CHART_SESSION_CONTAINER_SELECT_ITEM = "Chart session";

    private const string CUSTOM_OPEN_SESSION_NAME_SI = "Open time";
    private const string CUSTOM_CLOSE_SESSION_NAME_SI = "Close time";
    private const string RESET_PERIOD_NAME_SI = "ResetPeriod";
    private const string SESSION_TEMPLATE_NAME_SI = "sessionsTemplate";
    private const string RESET_TIME_NAME_SI = "ResetTime";

    private const string RESET_TYPE_NAME_SI = "Reset type";
    private const string BY_PERIOD_SESSION_TYPE = "By period";
    private const string FULL_HISTORY_SESSION_TYPE = "Full range";
    private const string SPECIFIED_SESSION_TYPE = "Specified session";
    private const string CUSTOM_RANGE_SESSION_TYPE = "Custom range";

    private const string LINE_COLORS_SI = "ColorLines";
    private const string CLOSE_LINE_COLOR_BY_SI = "CloseLineColorBy";
    private const string MA_LINE_COLORS_SI = "MAColorLines";
    private const string MA_LINE_COLOR_BY_SI = "MALineColorBy";
    private const string MA_TYPE_NAME_SI = "Average Type";
    private const string MA_PERIOD_NAME_SI = "Period of Moving Average";

    private const string SHOW_WICKS_SI = "ShowWicks";
    #endregion Consts

    #region Parameters

    [InputParameter("Delta source", 1, variants: new object[]
    {
        BY_VOLUME_TYPE, CumulativeDeltaSourceType.Volume,
        BY_TRADES_TYPE, CumulativeDeltaSourceType.Trades
    })]
    public CumulativeDeltaSourceType DeltaSourceType;

    [InputParameter(RESET_TYPE_NAME_SI, 4, variants: new object[]
    {
        BY_PERIOD_SESSION_TYPE, CumulativeDeltaSessionMode.ByPeriod,
        FULL_HISTORY_SESSION_TYPE, CumulativeDeltaSessionMode.FullHistory,
        SPECIFIED_SESSION_TYPE, CumulativeDeltaSessionMode.SpecifiedSession,
        CUSTOM_RANGE_SESSION_TYPE, CumulativeDeltaSessionMode.CustomRange
    })]
    public CumulativeDeltaSessionMode SessionMode;

    public MaMode MaType = MaMode.SMA;

    public int MAPeriod = 20;

    private MALineColorOption maLineColorOption;

    private CloseLineColorOption closeLineСoloringOption;

    public ISessionsContainer SessionContainer
    {
        get
        {
            switch (this.SessionMode)
            {
                case CumulativeDeltaSessionMode.SpecifiedSession:
                    {
                        if (this.specifiedSessionContainerId == CHART_SESSION_CONTAINER_SELECT_ITEM)
                            return this.CurrentChart?.CurrentSessionContainer;
                        else
                            return this.selectedSessionContainer;
                    }

                case CumulativeDeltaSessionMode.CustomRange:
                    return this.customSessionContainer;

                case CumulativeDeltaSessionMode.ByPeriod:
                    return this.byPeriodSessionContainer ?? this.fullDaySessionContainer;

                case CumulativeDeltaSessionMode.FullHistory:
                default:
                    return this.fullDaySessionContainer;
            }
        }
    }
    private string specifiedSessionContainerId;
    private ISessionsContainer customSessionContainer;
    private ISessionsContainer fullDaySessionContainer;
    private ISessionsContainer selectedSessionContainer;
    private ISessionsContainer byPeriodSessionContainer;

    public DateTime CustomRangeStartTime
    {
        get
        {
            if (this.customRangeStartTime == default)
                this.customRangeStartTime = DateTime.SpecifyKind(DateTime.Today, DateTimeKind.Utc);

            return this.customRangeStartTime;
        }
        set => this.customRangeStartTime = DateTime.SpecifyKind(value, DateTimeKind.Utc);
    }
    private DateTime customRangeStartTime;

    public DateTime CustomRangeEndTime
    {
        get
        {
            if (this.customRangeEndTime == default)
                this.customRangeEndTime = DateTime.SpecifyKind(DateTime.Today.AddDays(1).AddSeconds(-1), DateTimeKind.Utc);

            return this.customRangeEndTime;
        }
        set => this.customRangeEndTime = DateTime.SpecifyKind(value, DateTimeKind.Utc);
    }
    private DateTime customRangeEndTime;

    public DateTime ByPeriodResetTime
    {
        get
        {
            if (this.byPeriodResetTime == default)
                this.byPeriodResetTime = DateTime.SpecifyKind(DateTime.Today, DateTimeKind.Utc); // 00:00
            return this.byPeriodResetTime;
        }
        set => this.byPeriodResetTime = DateTime.SpecifyKind(value, DateTimeKind.Utc);
    }
    private DateTime byPeriodResetTime;
    public Period ResetPeriod { get; private set; }

    public override string ShortName
    {
        get
        {
            return this.DeltaSourceType switch
            {
                CumulativeDeltaSourceType.Volume => $"{this.Name} ({BY_VOLUME_TYPE})",
                CumulativeDeltaSourceType.Trades => $"{this.Name} ({BY_TRADES_TYPE})",

                _ => this.Name,
            };
        }
    }

    private bool showWicks = true;

    private AreaBuilder currentAreaBuider;

    private IntervalGenerator intervalGenerator;

    // Count observed on the previous realtime update. It lets us determine
    // how many Renko/Range bars were actually created by one market update.
    private int lastKnownCount;

    // Absolute chronological index of the EARLIEST CLOSED bar whose
    // VolumeAnalysisData.Total was unavailable when it was calculated.
    // -1 means there is no pending bar.
    private int earliestPendingBarIndex = -1;

    private Color upLineColor;
    private Color downLineColor;

    private Color maUpLineColor;
    private Color maDownLineColor;

    private Indicator ma;

    private HistoricalData calculationHistory;
    private Task loadingTask;
    private CancellationTokenSource cancellationSource;
    private volatile bool historyIsLoading;

    #endregion Parameters

    public IndicatorCumulativeDelta()
        : base()
    {
        this.LinesSeries[1].Style = LineStyle.Solid;
        this.AddLineSeries("MA", Color.Red, 2, LineStyle.Solid);
        this.LinesSeries[2].Visible = false;

        this.upLineColor = Color.FromArgb(0, 178, 89);
        this.downLineColor = Color.FromArgb(251, 87, 87);

        this.maUpLineColor = Color.Green;
        this.maDownLineColor = Color.Red;
        this.maLineColorOption = MALineColorOption.PriceCross;
        this.closeLineСoloringOption = CloseLineColorOption.Delta;

        this.Name = "Cumulative delta";

        this.AddLineLevel(0d, "Zero line", Color.Gray, 1, LineStyle.DashDot);

        this.DeltaSourceType = CumulativeDeltaSourceType.Volume;
        this.SessionMode = CumulativeDeltaSessionMode.ByPeriod;
        this.ResetPeriod = Period.DAY1;

        this.SeparateWindow = true;
        this.Folder="Bars data";
    }

    #region Overrides

    protected override void OnInit()
    {
        this.CustomRangeStartTime = DateTime.SpecifyKind(this.CustomRangeStartTime, DateTimeKind.Utc);
        this.CustomRangeEndTime = DateTime.SpecifyKind(this.CustomRangeEndTime, DateTimeKind.Utc);
        this.ByPeriodResetTime = DateTime.SpecifyKind(this.ByPeriodResetTime, DateTimeKind.Utc);

        var timeZone = this.GetTimeZone();
        var utcTimeZone = this.GetUtcTimeZone();

        this.fullDaySessionContainer = new CustomSessionsContainer("FullDaySession", timeZone, new CustomSession[]
        {
        this.CreateCustomSession(TimeSpan.Zero, new TimeSpan(23, 59, 59), timeZone.TimeZoneInfo)
        });

        switch (this.SessionMode)
        {
            case CumulativeDeltaSessionMode.CustomRange:
                {
                    this.customSessionContainer = new CustomSessionsContainer("CustomSession", utcTimeZone, new CustomSession[]
                    {
                this.CreateCustomSession(
                    this.CustomRangeStartTime.TimeOfDay,
                    this.CustomRangeEndTime.TimeOfDay,
                    utcTimeZone.TimeZoneInfo)
                    });
                    break;
                }

            case CumulativeDeltaSessionMode.ByPeriod:
                {
                    var resetTime = this.ByPeriodResetTime.TimeOfDay;

                    this.byPeriodSessionContainer = new CustomSessionsContainer("ByPeriodSession", utcTimeZone, new CustomSession[]
                    {
                this.CreateCustomSession(
                    resetTime,
                    this.GetByPeriodSessionCloseTime(resetTime),
                    utcTimeZone.TimeZoneInfo)
                    });
                    break;
                }

            case CumulativeDeltaSessionMode.FullHistory:
            case CumulativeDeltaSessionMode.SpecifiedSession:
            default:
                break;
        }

        base.OnInit();

        this.lastKnownCount = 0;
        this.earliestPendingBarIndex = -1;
        this.intervalGenerator = null;

        this.ma = Core.Indicators.BuiltIn.MA(this.MAPeriod, PriceType.Close, this.MaType);
        this.CandleHistoricalData.AddIndicator(this.ma);

        this.AbortHistoryLoading();
        var token = this.cancellationSource.Token;
        this.loadingTask = Task.Factory.StartNew(() => this.HistoryDownload(token), token);
    }

    protected override void OnUpdate(UpdateArgs args)
    {
        if (this.Count == 0)
            return;

        if ((this.IsLoading || this.historyIsLoading) &&
            this.HistoricalData[0].VolumeAnalysisData?.Total == null &&
            this.calculationHistory == null)
            return;
        if (args.Reason == UpdateReason.HistoricalBar)
        {
            this.CalculateIndicatorByOffset(0, false);
            this.lastKnownCount = this.Count;
            return;
        }
        if (this.lastKnownCount <= 0 || this.lastKnownCount > this.Count)
        {
            this.lastKnownCount = this.Count;
            this.CalculateIndicatorByOffset(0, true);
            return;
        }

        int addedBars = this.Count - this.lastKnownCount;

        if (addedBars > 0 || args.Reason == UpdateReason.NewBar)
        {
            int maxOffset = addedBars > 0
                ? Math.Min(addedBars, this.Count - 1)
                : Math.Min(1, this.Count - 1);

            this.lastKnownCount = this.Count;
            if (this.TryResolveEarliestPendingBar())
                return;
            this.RecalculateBars(maxOffset, true);
            return;
        }
        this.CalculateIndicatorByOffset(0, true);
    }

    protected override void OnClear()
    {
        this.ResetRangeCalculationState();

        this.lastKnownCount = 0;
        this.earliestPendingBarIndex = -1;

        this.AbortHistoryLoading();

        base.OnClear();
    }

    public override IList<SettingItem> Settings
    {
        get
        {
            var settings = base.Settings;

            var separ = settings.FirstOrDefault()?.SeparatorGroup;

            var lineRelationVisibility = new SettingItemRelationVisibility("VisualStyle", new SelectItem("", (int)CandleDrawIndicatorVisualMode.Lines));
            var closeLineColorOptions = new List<SelectItem>()
            {
                new SelectItem(loc._("By Delta"), CloseLineColorOption.Delta),
                new SelectItem(loc._("By Sign"), CloseLineColorOption.Sign),
            };
            settings.Add(new SettingItemSelectorLocalized(CLOSE_LINE_COLOR_BY_SI, closeLineColorOptions.GetItemByValue(this.closeLineСoloringOption), closeLineColorOptions, 11)
            {
                Text = loc._("Coloring mode"),
                SeparatorGroup = separ,
                Relation = lineRelationVisibility
            });
            settings.Add(new SettingItemPairColor(LINE_COLORS_SI, new PairColor(this.upLineColor, this.downLineColor, loc._("Up"), loc._("Down")), 12)
            {
                Text = loc._("Lines"),
                SeparatorGroup = separ,
                Relation = lineRelationVisibility
            });

            //
            //
            //
            var defaultItem = new SelectItem(CHART_SESSION_CONTAINER_SELECT_ITEM);
            var items = new List<SelectItem> { defaultItem };
            items.AddRange(Core.Instance.CustomSessions.Select(s => new SelectItem(s.Name, s.Id)));

            var selectedItem = items.FirstOrDefault(i => i.Value.Equals(this.specifiedSessionContainerId)) ?? items.First();

            settings.Add(new SettingItemSelectorLocalized(SESSION_TEMPLATE_NAME_SI, selectedItem, items, 5)
            {
                Text = loc._("Sessions template"),
                SeparatorGroup = separ,
                Relation = new SettingItemRelationVisibility(RESET_TYPE_NAME_SI, new SelectItem("", (int)CumulativeDeltaSessionMode.SpecifiedSession))
            });

            //
            //
            //
            settings.Add(new SettingItemDateTime(CUSTOM_OPEN_SESSION_NAME_SI, this.CustomRangeStartTime, 6)
            {
                ValueChangingBehavior = SettingItemValueChangingBehavior.WithConfirmation,
                Format = DatePickerFormat.Time,
                SeparatorGroup = separ,
                Relation = new SettingItemRelationVisibility(RESET_TYPE_NAME_SI, new SelectItem("", (int)CumulativeDeltaSessionMode.CustomRange))
            });
            settings.Add(new SettingItemDateTime(CUSTOM_CLOSE_SESSION_NAME_SI, this.CustomRangeEndTime, 6)
            {
                ValueChangingBehavior = SettingItemValueChangingBehavior.WithConfirmation,
                Format = DatePickerFormat.Time,
                SeparatorGroup = separ,
                Relation = new SettingItemRelationVisibility(RESET_TYPE_NAME_SI, new SelectItem("", (int)CumulativeDeltaSessionMode.CustomRange))
            });
            settings.Add(new SettingItemDateTime(RESET_TIME_NAME_SI, this.ByPeriodResetTime, 8)
            {
                Text = loc._("Reset time"),
                ValueChangingBehavior = SettingItemValueChangingBehavior.WithConfirmation,
                Format = DatePickerFormat.Time,
                SeparatorGroup = separ,
                Relation = new SettingItemRelationVisibility(RESET_TYPE_NAME_SI, new SelectItem("", (int)CumulativeDeltaSessionMode.ByPeriod)),
            });
            //
            //
            //
            settings.Add(new SettingItemPeriod(RESET_PERIOD_NAME_SI, this.ResetPeriod, 7)
            {
                Text = loc._("Period"),
                ExcludedPeriods = new BasePeriod[] { BasePeriod.Tick, BasePeriod.Second, BasePeriod.Year },
                SeparatorGroup = separ,
                Relation = new SettingItemRelationVisibility(RESET_TYPE_NAME_SI, new SelectItem("", (int)CumulativeDeltaSessionMode.ByPeriod))
            });

            var maTypeOptions = new List<SelectItem>()
            {
                new SelectItem(loc._("Simple Moving Average"), MaMode.SMA),
                new SelectItem(loc._("Exponential Moving Average"), MaMode.EMA),
                new SelectItem(loc._("Smoothed Moving Average"), MaMode.SMMA),
                new SelectItem(loc._("Linearly Weighted Moving Average"), MaMode.LWMA)
            };
            settings.Add(new SettingItemSelectorLocalized(MA_TYPE_NAME_SI, maTypeOptions.GetItemByValue(this.MaType), maTypeOptions, 21)
            {
                Text = loc._("Average Type"),
                SeparatorGroup = separ
            });
            settings.Add(new SettingItemInteger(MA_PERIOD_NAME_SI, this.MAPeriod, 22)
            {
                Text = loc._("Period of Moving Average"),
                Minimum = 1,
                Maximum = 9999,
                SeparatorGroup = separ
            });

            var lineColorOptions = new List<SelectItem>()
            {
                new SelectItem(loc._("Price Cross"), MALineColorOption.PriceCross),
                new SelectItem(loc._("Value Change (Up/Down)"), MALineColorOption.ValueChange),
                new SelectItem(loc._("Solid Color"), MALineColorOption.SolidColor)
            };
            settings.Add(new SettingItemSelectorLocalized(MA_LINE_COLOR_BY_SI, lineColorOptions.GetItemByValue(this.maLineColorOption), lineColorOptions, 23)
            {
                Text = loc._("Color by"),
                SeparatorGroup = separ
            });

            settings.Add(new SettingItemPairColor(MA_LINE_COLORS_SI, new PairColor(this.maUpLineColor, this.maDownLineColor, loc._("Up"), loc._("Down")), 24)
            {
                Text = loc._("Lines"),
                SeparatorGroup = separ,
                Relation = new SettingItemRelationVisibility(MA_LINE_COLOR_BY_SI, new object[] { lineColorOptions[0], lineColorOptions[1] })
            });
            var candlesRelationVisibility = new SettingItemRelationVisibility(
                "VisualStyle",
                new SelectItem("", (int)CandleDrawIndicatorVisualMode.Candles)
            );

            settings.Add(new SettingItemBoolean(SHOW_WICKS_SI, this.showWicks, 11)
            {
                Text = loc._("Show wick, if available"),
                SeparatorGroup = separ,
                Relation = candlesRelationVisibility
            });


            return settings;
        }
        set
        {
            var holder = new SettingsHolder(value);
            base.Settings = value;

            var needRefresh = false;
            var needMARecalculate = false;
            var needMARecreate = false;

            if (holder.TryGetValue(SESSION_TEMPLATE_NAME_SI, out var item))
            {
                var newContainerId = item.GetValue<string>();

                if (newContainerId != this.specifiedSessionContainerId)
                {
                    this.specifiedSessionContainerId = newContainerId;
                    this.selectedSessionContainer = Core.Instance.CustomSessions[this.specifiedSessionContainerId];
                    needRefresh |= item.ValueChangingReason == SettingItemValueChangingReason.Manually;
                }
            }

            if (holder.TryGetValue(RESET_PERIOD_NAME_SI, out item))
            {
                var newValue = item.GetValue<Period>();

                if (this.ResetPeriod != newValue)
                {
                    this.ResetPeriod = newValue;
                    needRefresh |= item.ValueChangingReason == SettingItemValueChangingReason.Manually;
                }
            }

            if (holder.TryGetValue(CUSTOM_OPEN_SESSION_NAME_SI, out item))
            {
                var newValue = item.GetValue<DateTime>();

                if (this.CustomRangeStartTime.TimeOfDay != newValue.TimeOfDay)
                {
                    this.CustomRangeStartTime = new DateTime(newValue.Ticks, DateTimeKind.Utc);
                    needRefresh |= item.ValueChangingReason == SettingItemValueChangingReason.Manually;
                }
            }

            if (holder.TryGetValue(CUSTOM_CLOSE_SESSION_NAME_SI, out item))
            {
                var newValue = item.GetValue<DateTime>();

                if (this.CustomRangeEndTime.TimeOfDay != newValue.TimeOfDay)
                {
                    this.CustomRangeEndTime = new DateTime(newValue.Ticks, DateTimeKind.Utc);
                    needRefresh |= item.ValueChangingReason == SettingItemValueChangingReason.Manually;
                }
            }

            if (holder.TryGetValue(LINE_COLORS_SI, out item))
            {
                var newValue = item.GetValue<PairColor>();

                if (this.upLineColor != newValue.Color1 || this.downLineColor != newValue.Color2)
                {
                    this.upLineColor = newValue.Color1;
                    this.downLineColor = newValue.Color2;
                    needRefresh |= item.ValueChangingReason == SettingItemValueChangingReason.Manually;
                }
            }

            if (holder.TryGetValue(MA_TYPE_NAME_SI, out item))
            {
                var newValue = (MaMode)((SelectItem)item.Value).Value;

                if (this.MaType != newValue)
                {
                    this.MaType = newValue;

                    if (item.ValueChangingReason == SettingItemValueChangingReason.Manually)
                    {
                        needMARecalculate = true;
                        needMARecreate = true;
                    }
                }
            }

            if (holder.TryGetValue(MA_PERIOD_NAME_SI, out item))
            {
                var newValue = item.GetValue<int>();

                if (this.MAPeriod != newValue)
                {
                    this.MAPeriod = newValue;

                    if (item.ValueChangingReason == SettingItemValueChangingReason.Manually)
                    {
                        needMARecalculate = true;
                        needMARecreate = true;
                    }
                }
            }

            if (holder.TryGetValue(MA_LINE_COLOR_BY_SI, out item))
            {
                var newValue = (MALineColorOption)((SelectItem)item.Value).Value;

                if (this.maLineColorOption != newValue)
                {
                    this.maLineColorOption = newValue;
                    needMARecalculate |= item.ValueChangingReason == SettingItemValueChangingReason.Manually;
                }
            }

            if (holder.TryGetValue(MA_LINE_COLORS_SI, out item))
            {
                var newValue = item.GetValue<PairColor>();

                if (this.maUpLineColor != newValue.Color1 || this.maDownLineColor != newValue.Color2)
                {
                    this.maUpLineColor = newValue.Color1;
                    this.maDownLineColor = newValue.Color2;
                    needMARecalculate |= item.ValueChangingReason == SettingItemValueChangingReason.Manually;
                }
            }

            if (holder.TryGetValue(CLOSE_LINE_COLOR_BY_SI, out item))
            {
                var newValue = (CloseLineColorOption)((SelectItem)item.Value).Value;

                if (this.closeLineСoloringOption != newValue)
                {
                    this.closeLineСoloringOption = newValue;
                    needRefresh |= item.ValueChangingReason == SettingItemValueChangingReason.Manually;
                }
            }

            if (holder.TryGetValue(SHOW_WICKS_SI, out item))
            {
                var newValue = item.GetValue<bool>();

                if (this.showWicks != newValue)
                {
                    this.showWicks = newValue;
                    needRefresh |= item.ValueChangingReason == SettingItemValueChangingReason.Manually;
                }
            }
            if (holder.TryGetValue(RESET_TIME_NAME_SI, out item))
            {
                var newValue = item.GetValue<DateTime>();

                if (this.ByPeriodResetTime.TimeOfDay != newValue.TimeOfDay)
                {
                    this.ByPeriodResetTime = new DateTime(newValue.Ticks, DateTimeKind.Utc);
                    needRefresh |= item.ValueChangingReason == SettingItemValueChangingReason.Manually;
                }
            }
            //
            if (needRefresh)
                this.Refresh();
            else if (needMARecalculate)
                this.RecalculateMovingAverage(needMARecreate);
        }
    }

    #endregion Overrides

    #region Misc

    private void HistoryDownload(CancellationToken token)
    {
        HistoricalData loadedHistory = null;

        try
        {
            this.historyIsLoading = true;

            this.IsLoading = true;

            if (token.IsCancellationRequested || this.Symbol == null || this.HistoricalData == null)
                return;

            loadedHistory = this.Symbol.GetHistory(new HistoryRequestParameters()
            {
                Symbol = this.Symbol,
                FromTime = this.HistoricalData.FromTime,
                CancellationToken = token,
                Aggregation = this.HistoricalData.Aggregation,
                SessionsContainer = this.SessionContainer,
                ExcludeOutOfSession = false
            });

            if (token.IsCancellationRequested || loadedHistory == null || loadedHistory.Count == 0)
                return;

            var volumeProgress = loadedHistory.CalculateVolumeProfile(
                new VolumeAnalysisCalculationParameters()
                {
                    CalculatePriceLevels = false,
                    SessionsContainer = this.SessionContainer,
                    TimeZone = this.GetCalculationTimeZone()
                });

            volumeProgress?.Wait(token);

            if (token.IsCancellationRequested)
                return;

            this.calculationHistory = loadedHistory;
            loadedHistory = null;

            this.lastKnownCount = this.Count;
            this.earliestPendingBarIndex = -1;
            this.ResetRangeCalculationState();

            int maxOffset = this.Count - 1;

            if (maxOffset >= 0)
            {
                this.RecalculateBars(maxOffset, false, true);
                this.RecalculateMovingAverage(true);
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            Core.Loggers.Log(ex, "Cumulative delta: history loading", LoggingLevel.Error);
        }
        finally
        {
            loadedHistory?.Dispose();
            this.historyIsLoading = false;

            this.IsLoading =
                this.HistoricalData?.VolumeAnalysisCalculationProgress != null &&
                this.HistoricalData.VolumeAnalysisCalculationProgress.State !=
                    VolumeAnalysisCalculationState.Finished;
        }
    }

    private void AbortHistoryLoading()
    {
        this.cancellationSource?.Cancel();
        this.cancellationSource = new CancellationTokenSource();

        if (this.calculationHistory != null)
        {
            this.calculationHistory.Dispose();
            this.calculationHistory = null;
        }

        this.historyIsLoading = false;
    }

    private void RecalculateMovingAverage(bool recreateIndicator)
    {
        if (this.CandleHistoricalData == null || this.Count == 0)
            return;

        if (recreateIndicator || this.ma == null)
        {
            if (this.ma != null)
            {
                this.CandleHistoricalData.RemoveIndicator(this.ma);
                this.ma.Dispose();
            }

            this.ma = Core.Indicators.BuiltIn.MA(this.MAPeriod, PriceType.Close, this.MaType);
            this.CandleHistoricalData.AddIndicator(this.ma);
        }

        for (int offset = this.Count - 1; offset >= 0; offset--)
        {
            double maValue = this.ma.GetValue(offset);
            this.SetValue(maValue, 2, offset);

            if (double.IsNaN(maValue) || double.IsInfinity(maValue))
            {
                this.LinesSeries[2].RemoveMarker(offset);
                continue;
            }

            switch (this.maLineColorOption)
            {
                case MALineColorOption.PriceCross:
                    this.LinesSeries[2].SetMarker(
                        offset,
                        this.LinesSeries[1].GetValue(offset) > maValue
                            ? this.maUpLineColor
                            : this.maDownLineColor);
                    break;

                case MALineColorOption.ValueChange:
                    if (offset + 1 < this.Count)
                    {
                        double previousMA = this.LinesSeries[2].GetValue(offset + 1);

                        if (!double.IsNaN(previousMA) && !double.IsInfinity(previousMA))
                        {
                            this.LinesSeries[2].SetMarker(
                                offset,
                                maValue > previousMA
                                    ? this.maUpLineColor
                                    : this.maDownLineColor);
                        }
                        else
                        {
                            this.LinesSeries[2].RemoveMarker(offset);
                        }
                    }
                    else
                    {
                        this.LinesSeries[2].RemoveMarker(offset);
                    }
                    break;

                case MALineColorOption.SolidColor:
                    this.LinesSeries[2].RemoveMarker(offset);
                    break;
            }
        }
    }

    private void RecalculateBars(
        int maxOffset,
        bool trackPending,
        bool resetRangeState = false)
    {
        if (this.Count == 0)
            return;

        maxOffset = Math.Min(maxOffset, this.Count - 1);

        if (resetRangeState)
            this.ResetRangeCalculationState();

        for (int offset = maxOffset; offset >= 0; offset--)
            this.CalculateIndicatorByOffset(offset, trackPending);
    }
    private void CalculateIndicatorByOffset(int offset, bool trackPending)
    {
        if (offset < 0 || this.Count <= offset)
            return;

        DateTime time = this.HistoricalData[offset].TimeLeft;
        var sessionContainer = this.SessionContainer;

        if (this.SessionMode == CumulativeDeltaSessionMode.SpecifiedSession ||
            this.SessionMode == CumulativeDeltaSessionMode.CustomRange)
        {
            if (sessionContainer == null || !sessionContainer.ContainsDate(time))
            {
                this.currentAreaBuider?.Reset();
                this.ClearBar(offset);
                return;
            }
        }

        var total = this.GetVolumeAnalysisTotal(offset);
        if (total == null)
        {
            if (trackPending && offset > 0)
            {
                int barIndex = this.GetAbsoluteBarIndex(offset);

                if (this.earliestPendingBarIndex < 0 ||
                    barIndex < this.earliestPendingBarIndex)
                {
                    this.earliestPendingBarIndex = barIndex;
                }
            }

            this.ClearBar(offset);
            return;
        }


        Interval<DateTime> range;
        if (this.currentAreaBuider != null &&
            this.IsAreaBuilderCompatible(this.currentAreaBuider) &&
            this.currentAreaBuider.Contains(time))
        {
            range = this.currentAreaBuider.Range;
        }
        else
        {
            range = this.GetAccumulationRange(time);

            if (range.IsEmpty)
                return;

            this.currentAreaBuider?.Dispose();
            this.currentAreaBuider = this.CreateAreaBuilder(range);
        }


        double previousClose = this.GetPreviousClose(offset, range);


        this.currentAreaBuider.Calculate(previousClose, total);

        this.SetValues(
            this.currentAreaBuider.Bar.Open,
            this.currentAreaBuider.Bar.High,
            this.currentAreaBuider.Bar.Low,
            this.currentAreaBuider.Bar.Close,
            offset);

        bool isUpColor = this.closeLineСoloringOption switch
        {
            CloseLineColorOption.Sign => this.currentAreaBuider.Bar.Close > 0,

            CloseLineColorOption.Delta =>
                (this.DeltaSourceType == CumulativeDeltaSourceType.Volume && total.Delta > 0) ||
                (this.DeltaSourceType == CumulativeDeltaSourceType.Trades &&
                 (total.BuyTrades - total.SellTrades) > 0),

            _ => true,
        };

        this.LinesSeries[1].SetMarker(
            offset,
            isUpColor ? this.upLineColor : this.downLineColor);

        if (this.Count > offset && this.Count > this.MAPeriod)
        {
            switch (this.maLineColorOption)
            {
                case MALineColorOption.PriceCross:
                    this.LinesSeries[2].SetMarker(
                        offset,
                        this.LinesSeries[1].GetValue(offset) > this.LinesSeries[2].GetValue(offset)
                            ? this.maUpLineColor
                            : this.maDownLineColor);
                    break;

                case MALineColorOption.ValueChange:
                    if (offset + 1 < this.Count)
                    {
                        this.LinesSeries[2].SetMarker(
                            offset,
                            this.LinesSeries[2].GetValue(offset) > this.LinesSeries[2].GetValue(offset + 1)
                                ? this.maUpLineColor
                                : this.maDownLineColor);
                    }
                    break;

                case MALineColorOption.SolidColor:
                    this.LinesSeries[2].RemoveMarker(offset);
                    break;
            }
        }
    }

    private void ClearBar(int offset)
    {
        this.SetValue(double.NaN, 0, offset);
        this.SetValue(double.NaN, 1, offset);
        this.SetValue(double.NaN, 2, offset);

        this.LinesSeries[1].RemoveMarker(offset);
        this.LinesSeries[2].RemoveMarker(offset);
    }

    private int GetAbsoluteBarIndex(int offset)
    {
        return this.Count - 1 - offset;
    }

    private int GetOffsetByAbsoluteBarIndex(int barIndex)
    {
        return this.Count - 1 - barIndex;
    }

    private int GetCalculationHistoryOffset(int offset)
    {
        if (offset < 0 || offset >= this.Count || this.calculationHistory == null || this.calculationHistory.Count == 0)
            return -1;

        long ticksLeft = this.HistoricalData[offset].TicksLeft;
        int calculationOffset = (int)this.calculationHistory.GetIndexByTime(ticksLeft, SeekOriginHistory.End);

        if (calculationOffset < 0 || calculationOffset >= this.calculationHistory.Count)
            return -1;

        if (this.calculationHistory[calculationOffset].TicksLeft != ticksLeft)
            return -1;

        return calculationOffset;
    }

    private VolumeAnalysisItem GetVolumeAnalysisTotal(int offset)
    {
        if (offset < 0 || offset >= this.Count)
            return null;

        var total = this.HistoricalData[offset].VolumeAnalysisData?.Total;

        if (total != null)
            return total;

        int calculationOffset = this.GetCalculationHistoryOffset(offset);

        if (calculationOffset < 0)
            return null;

        return this.calculationHistory[calculationOffset].VolumeAnalysisData?.Total;
    }

    private bool TryResolveEarliestPendingBar()
    {
        if (this.earliestPendingBarIndex < 0 || this.Count == 0)
            return false;

        int offset = this.GetOffsetByAbsoluteBarIndex(this.earliestPendingBarIndex);


        if (offset <= 0 || offset >= this.Count)
        {
            this.earliestPendingBarIndex = -1;
            return false;
        }

        var total = this.GetVolumeAnalysisTotal(offset);

        if (total == null)
            return false;

        int recalcFromOffset = offset;

        this.earliestPendingBarIndex = -1;

        this.RecalculateBars(recalcFromOffset, true, true);

        return true;
    }

    private Interval<DateTime> GetAccumulationRange(DateTime time)
    {
        if (this.SessionMode == CumulativeDeltaSessionMode.FullHistory)
            return new Interval<DateTime>(time, DateTime.MaxValue);

        var sessionContainer = this.SessionContainer;

        if (sessionContainer == null)
            return default;

        if (this.intervalGenerator == null)
        {
            this.intervalGenerator = new IntervalGenerator(
                time,
                this.GetStepPeriod(),
                sessionContainer,
                this.GetCalculationTimeZone());
        }
        else if (!this.intervalGenerator.Current.Contains(time))
            this.intervalGenerator.MoveUntil(time);
        return this.intervalGenerator.Current;
    }
    private void ResetRangeCalculationState()
    {
        this.intervalGenerator = null;

        if (this.currentAreaBuider != null)
        {
            this.currentAreaBuider.Dispose();
            this.currentAreaBuider = null;
        }
    }

    private double GetPreviousClose(int offset, Interval<DateTime> currentRange)
    {
        for (int i = offset + 1; i < this.Count; i++)
        {
            if (this.SessionMode != CumulativeDeltaSessionMode.FullHistory &&
                !currentRange.Contains(this.HistoricalData[i].TimeLeft))
                break;

            double value = this.LinesSeries[1].GetValue(i);

            if (!double.IsNaN(value) && !double.IsInfinity(value))
                return value;
        }

        return 0d;
    }

    private bool IsAreaBuilderCompatible(AreaBuilder areaBuilder)
    {
        return this.DeltaSourceType switch
        {
            CumulativeDeltaSourceType.Trades => areaBuilder is AreaBuilderByTrades,
            _ => areaBuilder is AreaBuilderByVolume,
        };
    }

    protected override void SetValues(double open, double high, double low, double close, int offset)
    {
        if (!IsValidPrice(open) || !IsValidPrice(close))
            return;
        if (!this.showWicks)
        {
            high = Math.Max(open, close);
            low  = Math.Min(open, close);
        }
        base.SetValues(open, high, low, close, offset);

        if (this.Count > offset && this.Count > this.MAPeriod)
            this.SetValue(this.ma.GetValue(offset), 2, offset);
    }

    private TradingPlatform.BusinessLayer.TimeZone GetTimeZone()
    {
        return this.CurrentChart?.CurrentTimeZone ?? Core.Instance.TimeUtils.SelectedTimeZone;
    }
    private TradingPlatform.BusinessLayer.TimeZone GetUtcTimeZone()
    {
        return new TradingPlatform.BusinessLayer.TimeZone(TimeZoneType.Specific, TimeZoneInfo.Utc);
    }
    private TradingPlatform.BusinessLayer.TimeZone GetCalculationTimeZone()
    {
        if (this.SessionMode == CumulativeDeltaSessionMode.ByPeriod ||
            this.SessionMode == CumulativeDeltaSessionMode.CustomRange)
            return this.GetUtcTimeZone();

        return this.GetTimeZone();
    }
    private Period GetStepPeriod()
    {
        if (this.SessionMode == CumulativeDeltaSessionMode.ByPeriod)
            return this.ResetPeriod;
        else
            return Period.DAY1;
    }
    private CustomSession CreateCustomSession(TimeSpan open, TimeSpan close, TimeZoneInfo info)
    {
        var session = new CustomSession
        {
            OpenOffset = open,
            CloseOffset = close,
            IsActive = true,
            Name = "Main",
            Days = Enum.GetValues(typeof(DayOfWeek)).Cast<DayOfWeek>().ToArray(),
            Type = SessionType.Main
        };
        session.RecalculateOpenCloseTime(info);
        return session;
    }
    private AreaBuilder CreateAreaBuilder(Interval<DateTime> range)
    {
        return this.DeltaSourceType switch
        {
            CumulativeDeltaSourceType.Trades => new AreaBuilderByTrades(range),

            _ => new AreaBuilderByVolume(range),
        };
    }
    private TimeSpan GetByPeriodSessionCloseTime(TimeSpan resetTime)
    {
        var close = resetTime - TimeSpan.FromSeconds(1);

        if (close < TimeSpan.Zero)
            close += TimeSpan.FromDays(1);

        return close;
    }

    #endregion Misc

    #region IVolumeAnalysisIndicator

    bool IVolumeAnalysisIndicator.IsRequirePriceLevelsCalculation => false;
    public void VolumeAnalysisData_Loaded()
    {
        this.IsLoading = this.historyIsLoading;

        if (!this.historyIsLoading && this.Count > 0)
        {
            this.lastKnownCount = this.Count;
            this.earliestPendingBarIndex = -1;
            this.ResetRangeCalculationState();
            this.RecalculateBars(this.Count - 1, false, true);
            this.RecalculateMovingAverage(true);
        }
    }

    #endregion IVolumeAnalysisIndicator

    #region Nested

    public enum CumulativeDeltaSessionMode
    {
        ByPeriod,
        FullHistory,
        SpecifiedSession,
        CustomRange
    }
    public enum CumulativeDeltaSourceType
    {
        Volume,
        Trades
    }

    public enum MALineColorOption
    {
        PriceCross,
        ValueChange,
        SolidColor
    }

    public enum CloseLineColorOption
    {
        Delta,
        Sign
    }

    abstract class AreaBuilder : IDisposable
    {
        internal Interval<DateTime> Range { get; }
        internal BarBuilder Bar { get; private set; }

        protected AreaBuilder(Interval<DateTime> range)
        {
            this.Range = range;
            this.Bar = new BarBuilder();
        }

        internal void Calculate(double previousClose, VolumeAnalysisItem total)
        {
            this.Bar.Clear();

            this.Bar.Open = previousClose;
            this.Bar.High = previousClose;
            this.Bar.Low = previousClose;
            this.Bar.Close = previousClose;

            if (total != null)
                this.Update(total);
        }
        internal abstract void Update(VolumeAnalysisItem total);
        internal bool Contains(DateTime dt) => this.Range.Contains(dt);
        internal void Reset()
        {
            this.Bar.Clear();
            this.Bar.Open = 0d;
            this.Bar.High = 0d;
            this.Bar.Low = 0d;
            this.Bar.Close = 0d;
        }

        public void Dispose()
        {
            this.Bar = null;
        }
    }
    sealed class AreaBuilderByVolume : AreaBuilder
    {
        public AreaBuilderByVolume(Interval<DateTime> range)
            : base(range)
        { }

        internal override void Update(VolumeAnalysisItem total)
        {
            this.Bar.Close = this.Bar.Open + total.Delta;

            this.Bar.High =
                !double.IsNaN(total.MaxDelta) && total.MaxDelta != double.MinValue
                    ? this.Bar.Open + Math.Abs(total.MaxDelta)
                    : Math.Max(this.Bar.Close, this.Bar.Open);

            this.Bar.Low =
                !double.IsNaN(total.MinDelta) && total.MinDelta != double.MaxValue
                    ? this.Bar.Open - Math.Abs(total.MinDelta)
                    : Math.Min(this.Bar.Close, this.Bar.Open);
        }
    }
    sealed class AreaBuilderByTrades : AreaBuilder
    {
        public AreaBuilderByTrades(Interval<DateTime> range)
            : base(range)
        { }

        internal override void Update(VolumeAnalysisItem total)
        {
            this.Bar.Close =
                this.Bar.Open +
                (total.BuyTrades - total.SellTrades);

            this.Bar.High = Math.Max(this.Bar.Close, this.Bar.Open);
            this.Bar.Low = Math.Min(this.Bar.Close, this.Bar.Open);
        }
    }

    internal class BarBuilder
    {
        public double Open { get; internal set; }
        public double High { get; internal set; }
        public double Low { get; internal set; }
        public double Close { get; internal set; }

        public BarBuilder()
        {
            this.Clear();
        }

        internal void Clear()
        {
            this.Open = double.NaN;
            this.High = double.NaN;
            this.Low = double.NaN;
            this.Close = double.NaN;
        }
    }

    #endregion Nested
}
