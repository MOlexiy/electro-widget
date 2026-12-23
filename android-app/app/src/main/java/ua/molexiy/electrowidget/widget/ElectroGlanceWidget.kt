package ua.molexiy.electrowidget.widget

import android.content.Context
import androidx.compose.runtime.Composable
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import androidx.glance.GlanceId
import androidx.glance.GlanceModifier
import androidx.glance.LocalSize
import androidx.glance.action.ActionParameters
import androidx.glance.action.actionParametersOf
import androidx.glance.action.actionStartActivity
import androidx.glance.action.clickable
import androidx.glance.appwidget.GlanceAppWidget
import androidx.glance.appwidget.GlanceAppWidgetReceiver
import androidx.glance.appwidget.SizeMode
import androidx.glance.appwidget.action.ActionCallback
import androidx.glance.appwidget.action.actionRunCallback
import androidx.glance.appwidget.cornerRadius
import androidx.glance.appwidget.provideContent
import androidx.glance.appwidget.updateAll
import androidx.glance.background
import androidx.glance.layout.Alignment
import androidx.glance.layout.Box
import androidx.glance.layout.Column
import androidx.glance.layout.Row
import androidx.glance.layout.Spacer
import androidx.glance.layout.fillMaxSize
import androidx.glance.layout.fillMaxWidth
import androidx.glance.layout.height
import androidx.glance.layout.padding
import androidx.glance.layout.size
import androidx.glance.layout.width
import androidx.glance.text.FontWeight
import androidx.glance.text.Text
import androidx.glance.text.TextStyle
import androidx.glance.unit.ColorProvider
import ua.molexiy.electrowidget.core.IntervalProgressState
import ua.molexiy.electrowidget.core.KyivTime
import ua.molexiy.electrowidget.core.PowerIndicatorState
import ua.molexiy.electrowidget.core.PowerStatusSnapshot
import ua.molexiy.electrowidget.core.SavedLocationProfile
import ua.molexiy.electrowidget.core.ScheduleEvaluator
import ua.molexiy.electrowidget.data.AppPersistedState
import ua.molexiy.electrowidget.data.AppPreferences
import ua.molexiy.electrowidget.data.ElectroRepository
import ua.molexiy.electrowidget.ui.MainActivity
import java.time.Instant
import java.time.format.DateTimeFormatter

private val WIDGET_TIME_FMT = DateTimeFormatter.ofPattern("HH:mm")

class ElectroGlanceWidget : GlanceAppWidget() {

    override val sizeMode: SizeMode = SizeMode.Exact

    override suspend fun provideGlance(context: Context, id: GlanceId) {
        val prefs = AppPreferences(context)
        val initialState = prefs.getState()

        provideContent {
            val state by prefs.stateFlow.collectAsState(initial = initialState)
            ElectroWidgetContent(state = state)
        }
    }

    companion object {
        val KEY_LOCATION_ID = ActionParameters.Key<String>("location_id")

        suspend fun updateAllWidgets(context: Context) {
            runCatching {
                ElectroGlanceWidget().updateAll(context)
            }
        }
    }
}

@Composable
private fun ElectroWidgetContent(state: AppPersistedState) {
    val size = LocalSize.current
    val now = KyivTime.now()
    val active = state.activeLocation
    val activeSnapshot = ScheduleEvaluator.evaluate(
        nowKyiv = now,
        subQueue = active.subQueue,
        schedulesByDate = state.schedulesMapFor(active.providerId)
    )

    val locationStatuses: List<Pair<SavedLocationProfile, PowerIndicatorState>> =
        state.savedLocations.take(4).map { loc ->
            val snap = if (loc.id == active.id) {
                activeSnapshot
            } else {
                ScheduleEvaluator.evaluate(
                    nowKyiv = now,
                    subQueue = loc.subQueue,
                    schedulesByDate = state.schedulesMapFor(loc.providerId)
                )
            }
            loc to snap.indicatorState
        }

    val isMultiRow = size.height >= 110.dp

    val bgColor = Color(0xF0171A21)
    val cardBg = Color(0xFF212632)
    val chipBg = Color(0xFF252A36)
    val activeChipBg = Color(0xFF2D3E5E)
    val textPrimary = Color(0xFFF8FAFC)
    val textSecondary = Color(0xFFB4BDCB)
    val accentColor = indicatorColorFor(activeSnapshot.indicatorState)

    Box(
        modifier = GlanceModifier
            .fillMaxSize()
            .background(ColorProvider(bgColor))
            .cornerRadius(18.dp)
            .padding(
                horizontal = if (isMultiRow) 12.dp else 10.dp,
                vertical = if (isMultiRow) 10.dp else 6.dp
            )
    ) {
        if (!isMultiRow) {
            // Compact 1-row layout (fits Pixel 9 Pro XL 1-row cleanly, including group switcher with status dots)
            Column(
                modifier = GlanceModifier.fillMaxSize(),
                verticalAlignment = Alignment.CenterVertically
            ) {
                Row(
                    modifier = GlanceModifier
                        .fillMaxWidth()
                        .clickable(actionStartActivity<MainActivity>()),
                    verticalAlignment = Alignment.CenterVertically
                ) {
                    Box(
                        modifier = GlanceModifier
                            .size(10.dp)
                            .background(ColorProvider(accentColor))
                            .cornerRadius(5.dp)
                    ) {}

                    Spacer(modifier = GlanceModifier.width(7.dp))

                    Column(modifier = GlanceModifier.defaultWeight()) {
                        Row(verticalAlignment = Alignment.CenterVertically) {
                            Text(
                                text = activeSnapshot.headline,
                                style = TextStyle(
                                    color = ColorProvider(textPrimary),
                                    fontSize = 13.sp,
                                    fontWeight = FontWeight.Bold
                                ),
                                maxLines = 1
                            )
                            Spacer(modifier = GlanceModifier.width(5.dp))
                            Text(
                                text = activeSnapshot.subtitle,
                                style = TextStyle(
                                    color = ColorProvider(textSecondary),
                                    fontSize = 11.sp
                                ),
                                maxLines = 1
                            )
                        }
                        if (state.savedLocations.size <= 1) {
                            Text(
                                text = active.chipTitle,
                                style = TextStyle(
                                    color = ColorProvider(Color(0xFF93C5FD)),
                                    fontSize = 11.sp
                                ),
                                maxLines = 1
                            )
                        }
                    }

                    RefreshButton(sizeDp = 26, bgColor = chipBg, textColor = textPrimary)
                }

                if (state.savedLocations.size > 1) {
                    Spacer(modifier = GlanceModifier.height(5.dp))
                    LocationChipsRow(
                        items = locationStatuses,
                        activeId = active.id,
                        chipBg = chipBg,
                        activeChipBg = activeChipBg,
                        textPrimary = textPrimary,
                        textSecondary = textSecondary,
                        compact = true
                    )
                }
            }
        } else {
            // Expanded 2+ row layout (fills height nicely with schedule card + group switcher with live dots)
            Column(modifier = GlanceModifier.fillMaxSize()) {
                // Header row
                Row(
                    modifier = GlanceModifier
                        .fillMaxWidth()
                        .clickable(actionStartActivity<MainActivity>()),
                    verticalAlignment = Alignment.CenterVertically
                ) {
                    Box(
                        modifier = GlanceModifier
                            .size(12.dp)
                            .background(ColorProvider(accentColor))
                            .cornerRadius(6.dp)
                    ) {}

                    Spacer(modifier = GlanceModifier.width(8.dp))

                    Column(modifier = GlanceModifier.defaultWeight()) {
                        Row(verticalAlignment = Alignment.CenterVertically) {
                            Text(
                                text = activeSnapshot.headline,
                                style = TextStyle(
                                    color = ColorProvider(textPrimary),
                                    fontSize = 15.sp,
                                    fontWeight = FontWeight.Bold
                                ),
                                maxLines = 1
                            )
                            Spacer(modifier = GlanceModifier.width(6.dp))
                            Text(
                                text = active.chipTitle,
                                style = TextStyle(
                                    color = ColorProvider(Color(0xFF93C5FD)),
                                    fontSize = 12.sp,
                                    fontWeight = FontWeight.Medium
                                ),
                                maxLines = 1
                            )
                        }
                        Text(
                            text = activeSnapshot.subtitle,
                            style = TextStyle(
                                color = ColorProvider(textSecondary),
                                fontSize = 12.sp
                            ),
                            maxLines = 1
                        )
                    }

                    RefreshButton(sizeDp = 30, bgColor = chipBg, textColor = textPrimary)
                }

                Spacer(modifier = GlanceModifier.height(8.dp))

                // Schedule summary card (Today + Tomorrow)
                ScheduleSummaryBox(
                    snapshot = activeSnapshot,
                    cardBg = cardBg,
                    textPrimary = textPrimary,
                    textSecondary = textSecondary,
                    modifier = GlanceModifier
                        .fillMaxWidth()
                        .clickable(actionStartActivity<MainActivity>())
                )

                Spacer(modifier = GlanceModifier.defaultWeight())

                // Bottom row: either interactive saved locations switcher or sync footer
                if (state.savedLocations.size > 1) {
                    LocationChipsRow(
                        items = locationStatuses,
                        activeId = active.id,
                        chipBg = chipBg,
                        activeChipBg = activeChipBg,
                        textPrimary = textPrimary,
                        textSecondary = textSecondary,
                        compact = false
                    )
                } else {
                    val syncLabel = state.lastSyncEpochMs?.let {
                        val t = WIDGET_TIME_FMT.format(Instant.ofEpochMilli(it).atZone(KyivTime.ZONE))
                        "${active.region.shortBadgePrefix} • оновлено о $t"
                    } ?: active.region.displayName
                    Text(
                        text = syncLabel,
                        style = TextStyle(
                            color = ColorProvider(Color(0xFF7B8798)),
                            fontSize = 10.sp
                        ),
                        maxLines = 1
                    )
                }
            }
        }
    }
}

@Composable
private fun ScheduleSummaryBox(
    snapshot: PowerStatusSnapshot,
    cardBg: Color,
    textPrimary: Color,
    textSecondary: Color,
    modifier: GlanceModifier = GlanceModifier
) {
    val upcomingToday = snapshot.todayIntervals
        .filter { it.state != IntervalProgressState.PAST }
        .take(3)

    Column(
        modifier = modifier
            .background(ColorProvider(cardBg))
            .cornerRadius(12.dp)
            .padding(horizontal = 10.dp, vertical = 7.dp)
    ) {
        when {
            !snapshot.hasTodaySchedule -> {
                Text(
                    text = "Сьогодні: очікування графіка",
                    style = TextStyle(color = ColorProvider(textSecondary), fontSize = 11.sp),
                    maxLines = 1
                )
            }
            snapshot.isEmergencyShutdown -> {
                Text(
                    text = "⚠ Екстрені відключення — графіки не діють",
                    style = TextStyle(color = ColorProvider(Color(0xFFFBBF24)), fontSize = 11.sp, fontWeight = FontWeight.Medium),
                    maxLines = 1
                )
            }
            upcomingToday.isEmpty() -> {
                Text(
                    text = "Сьогодні: відключень більше немає",
                    style = TextStyle(color = ColorProvider(Color(0xFF86EFAC)), fontSize = 11.sp, fontWeight = FontWeight.Medium),
                    maxLines = 1
                )
            }
            else -> {
                val formatted = upcomingToday.joinToString("  •  ") { view ->
                    if (view.state == IntervalProgressState.CURRENT) "● ${view.interval.format()}"
                    else view.interval.format()
                }
                Text(
                    text = "Сьогодні: $formatted",
                    style = TextStyle(color = ColorProvider(textPrimary), fontSize = 11.sp),
                    maxLines = 1
                )
            }
        }

        if (snapshot.hasTomorrowSchedule) {
            Spacer(modifier = GlanceModifier.height(3.dp))
            val tomorrowText = if (snapshot.tomorrowIntervals.isEmpty()) {
                "Завтра: без відключень"
            } else {
                "Завтра: " + snapshot.tomorrowIntervals.take(3).joinToString("  •  ") { it.interval.format() }
            }
            Text(
                text = tomorrowText,
                style = TextStyle(color = ColorProvider(textSecondary), fontSize = 10.sp),
                maxLines = 1
            )
        }
    }
}

@Composable
private fun LocationChipsRow(
    items: List<Pair<SavedLocationProfile, PowerIndicatorState>>,
    activeId: String,
    chipBg: Color,
    activeChipBg: Color,
    textPrimary: Color,
    textSecondary: Color,
    compact: Boolean
) {
    Row(
        modifier = GlanceModifier.fillMaxWidth(),
        verticalAlignment = Alignment.CenterVertically
    ) {
        items.forEachIndexed { index, (loc, status) ->
            if (index > 0) Spacer(modifier = GlanceModifier.width(5.dp))
            val isSelected = loc.id == activeId
            val dotColor = indicatorColorFor(status)
            val rawLabel = if (loc.isPrimary) "★ ${loc.chipTitle}" else loc.chipTitle
            val maxChars = if (items.size >= 4) 8 else if (items.size == 3) 10 else 13
            val label = if (rawLabel.length > maxChars) rawLabel.take(maxChars - 1) + "…" else rawLabel

            Row(
                modifier = GlanceModifier
                    .background(ColorProvider(if (isSelected) activeChipBg else chipBg))
                    .cornerRadius(9.dp)
                    .padding(
                        horizontal = if (compact) 6.dp else 8.dp,
                        vertical = if (compact) 3.dp else 5.dp
                    )
                    .clickable(
                        actionRunCallback<SelectLocationWidgetAction>(
                            actionParametersOf(ElectroGlanceWidget.KEY_LOCATION_ID to loc.id)
                        )
                    ),
                verticalAlignment = Alignment.CenterVertically
            ) {
                Box(
                    modifier = GlanceModifier
                        .size(if (compact) 6.dp else 7.dp)
                        .background(ColorProvider(dotColor))
                        .cornerRadius(4.dp)
                ) {}
                Spacer(modifier = GlanceModifier.width(4.dp))
                Text(
                    text = label,
                    style = TextStyle(
                        color = ColorProvider(if (isSelected) textPrimary else textSecondary),
                        fontSize = if (compact) 10.sp else 11.sp,
                        fontWeight = if (isSelected) FontWeight.Bold else FontWeight.Normal
                    ),
                    maxLines = 1
                )
            }
        }
    }
}

@Composable
private fun RefreshButton(sizeDp: Int, bgColor: Color, textColor: Color) {
    Box(
        modifier = GlanceModifier
            .size(sizeDp.dp)
            .background(ColorProvider(bgColor))
            .cornerRadius((sizeDp / 2).dp)
            .clickable(actionRunCallback<RefreshWidgetAction>()),
        contentAlignment = Alignment.Center
    ) {
        Text(
            text = "↻",
            style = TextStyle(
                color = ColorProvider(textColor),
                fontSize = if (sizeDp <= 26) 13.sp else 15.sp,
                fontWeight = FontWeight.Bold
            )
        )
    }
}

private fun indicatorColorFor(state: PowerIndicatorState): Color = when (state) {
    PowerIndicatorState.POWER_ON -> Color(0xFF22C55E)
    PowerIndicatorState.OUTAGE_SOON -> Color(0xFFF59E0B)
    PowerIndicatorState.POWER_OFF -> Color(0xFFEF4444)
    PowerIndicatorState.UNKNOWN -> Color(0xFF64748B)
}

class RefreshWidgetAction : ActionCallback {
    override suspend fun onAction(
        context: Context,
        glanceId: GlanceId,
        parameters: ActionParameters
    ) {
        ElectroRepository(context).refreshAll(notifyOnChanges = false)
        ElectroGlanceWidget().update(context, glanceId)
    }
}

class SelectLocationWidgetAction : ActionCallback {
    override suspend fun onAction(
        context: Context,
        glanceId: GlanceId,
        parameters: ActionParameters
    ) {
        val id = parameters[ElectroGlanceWidget.KEY_LOCATION_ID] ?: return
        val updated = AppPreferences(context).activateLocation(id)
        ElectroGlanceWidget().update(context, glanceId)
        ElectroGlanceWidget.updateAllWidgets(context)
        ua.molexiy.electrowidget.worker.WidgetBoundaryScheduler.scheduleNextBoundary(context, updated)
    }
}

class ElectroWidgetReceiver : GlanceAppWidgetReceiver() {
    override val glanceAppWidget: GlanceAppWidget = ElectroGlanceWidget()
}
