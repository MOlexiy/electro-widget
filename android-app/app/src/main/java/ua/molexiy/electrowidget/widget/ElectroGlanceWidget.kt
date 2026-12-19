package ua.molexiy.electrowidget.widget

import android.content.Context
import androidx.compose.runtime.Composable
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
import ua.molexiy.electrowidget.core.ScheduleEvaluator
import ua.molexiy.electrowidget.data.AppPersistedState
import ua.molexiy.electrowidget.data.AppPreferences
import ua.molexiy.electrowidget.data.ElectroRepository
import ua.molexiy.electrowidget.ui.MainActivity

class ElectroGlanceWidget : GlanceAppWidget() {

    override val sizeMode: SizeMode = SizeMode.Exact

    override suspend fun provideGlance(context: Context, id: GlanceId) {
        val state = AppPreferences(context).getState()
        val active = state.activeLocation
        val schedules = state.schedulesMapFor(active.providerId)
        val snapshot = ScheduleEvaluator.evaluate(KyivTime.now(), active.subQueue, schedules)

        provideContent {
            ElectroWidgetContent(state = state, snapshot = snapshot)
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
private fun ElectroWidgetContent(
    state: AppPersistedState,
    snapshot: PowerStatusSnapshot
) {
    val size = LocalSize.current
    val active = state.activeLocation
    val isTall = size.height >= 108.dp

    val bgColor = Color(0xEE171A21)
    val chipBg = Color(0xFF252A35)
    val activeChipBg = Color(0xFF334155)
    val textPrimary = Color(0xFFF8FAFC)
    val textSecondary = Color(0xFFB4BDCB)
    val accentColor = when (snapshot.indicatorState) {
        PowerIndicatorState.POWER_ON -> Color(0xFF22C55E)
        PowerIndicatorState.OUTAGE_SOON -> Color(0xFFF59E0B)
        PowerIndicatorState.POWER_OFF -> Color(0xFFEF4444)
        PowerIndicatorState.UNKNOWN -> Color(0xFF64748B)
    }

    Box(
        modifier = GlanceModifier
            .fillMaxSize()
            .background(ColorProvider(bgColor))
            .cornerRadius(18.dp)
            .padding(horizontal = 12.dp, vertical = 10.dp)
    ) {
        Column(modifier = GlanceModifier.fillMaxSize()) {
            // Top status row (tap opens MainActivity)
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
                            text = snapshot.headline,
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
                        text = snapshot.subtitle,
                        style = TextStyle(
                            color = ColorProvider(textSecondary),
                            fontSize = 12.sp
                        ),
                        maxLines = 1
                    )
                }

                // Quick refresh button
                Box(
                    modifier = GlanceModifier
                        .size(30.dp)
                        .background(ColorProvider(chipBg))
                        .cornerRadius(15.dp)
                        .clickable(actionRunCallback<RefreshWidgetAction>()),
                    contentAlignment = Alignment.Center
                ) {
                    Text(
                        text = "↻",
                        style = TextStyle(
                            color = ColorProvider(textPrimary),
                            fontSize = 15.sp,
                            fontWeight = FontWeight.Bold
                        )
                    )
                }
            }

            if (isTall) {
                Spacer(modifier = GlanceModifier.height(8.dp))

                // Upcoming outage intervals for today
                val upcoming = snapshot.todayIntervals
                    .filter { it.state != IntervalProgressState.PAST }
                    .take(3)

                if (upcoming.isNotEmpty()) {
                    val intervalsLine = upcoming.joinToString("  •  ") { view ->
                        val prefix = if (view.state == IntervalProgressState.CURRENT) "● " else ""
                        "$prefix${view.interval.format()}"
                    }
                    Text(
                        text = "Сьогодні: $intervalsLine",
                        style = TextStyle(
                            color = ColorProvider(textSecondary),
                            fontSize = 11.sp
                        ),
                        maxLines = 1
                    )
                } else if (snapshot.hasTodaySchedule && !snapshot.isEmergencyShutdown) {
                    Text(
                        text = "Сьогодні відключень більше немає",
                        style = TextStyle(
                            color = ColorProvider(Color(0xFF86EFAC)),
                            fontSize = 11.sp
                        ),
                        maxLines = 1
                    )
                }

                // Quick location switcher when multiple locations are saved
                if (state.savedLocations.size > 1) {
                    Spacer(modifier = GlanceModifier.height(6.dp))
                    Row(
                        modifier = GlanceModifier.fillMaxWidth(),
                        verticalAlignment = Alignment.CenterVertically
                    ) {
                        state.savedLocations.take(4).forEachIndexed { index, loc ->
                            if (index > 0) Spacer(modifier = GlanceModifier.width(4.dp))
                            val isSelected = loc.id == active.id
                            Box(
                                modifier = GlanceModifier
                                    .background(ColorProvider(if (isSelected) activeChipBg else chipBg))
                                    .cornerRadius(8.dp)
                                    .padding(horizontal = 7.dp, vertical = 4.dp)
                                    .clickable(
                                        actionRunCallback<SelectLocationWidgetAction>(
                                            actionParametersOf(ElectroGlanceWidget.KEY_LOCATION_ID to loc.id)
                                        )
                                    )
                            ) {
                                val label = if (loc.isPrimary) "★ ${loc.chipTitle}" else loc.chipTitle
                                Text(
                                    text = if (label.length > 12) label.take(11) + "…" else label,
                                    style = TextStyle(
                                        color = ColorProvider(if (isSelected) textPrimary else textSecondary),
                                        fontSize = 10.sp,
                                        fontWeight = if (isSelected) FontWeight.Bold else FontWeight.Normal
                                    ),
                                    maxLines = 1
                                )
                            }
                        }
                    }
                }
            }
        }
    }
}

class RefreshWidgetAction : ActionCallback {
    override suspend fun onAction(
        context: Context,
        glanceId: GlanceId,
        parameters: ActionParameters
    ) {
        ElectroRepository(context).refreshAll(notifyOnChanges = false)
    }
}

class SelectLocationWidgetAction : ActionCallback {
    override suspend fun onAction(
        context: Context,
        glanceId: GlanceId,
        parameters: ActionParameters
    ) {
        val id = parameters[ElectroGlanceWidget.KEY_LOCATION_ID] ?: return
        AppPreferences(context).activateLocation(id)
        ElectroGlanceWidget.updateAllWidgets(context)
    }
}

class ElectroWidgetReceiver : GlanceAppWidgetReceiver() {
    override val glanceAppWidget: GlanceAppWidget = ElectroGlanceWidget()
}
