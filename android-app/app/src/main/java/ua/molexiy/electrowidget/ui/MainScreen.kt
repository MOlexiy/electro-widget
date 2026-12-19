package ua.molexiy.electrowidget.ui

import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.horizontalScroll
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.CircularProgressIndicator
import androidx.compose.material3.Scaffold
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import ua.molexiy.electrowidget.core.IntervalProgressState
import ua.molexiy.electrowidget.core.KyivTime
import ua.molexiy.electrowidget.core.PowerIndicatorState
import ua.molexiy.electrowidget.core.PowerStatusSnapshot
import ua.molexiy.electrowidget.core.SavedLocationProfile
import ua.molexiy.electrowidget.core.ScheduleChangeSeverity
import ua.molexiy.electrowidget.core.ScheduleEvaluator
import ua.molexiy.electrowidget.core.ScheduleIntervalView
import ua.molexiy.electrowidget.data.AppPersistedState
import ua.molexiy.electrowidget.data.StoredDiff
import java.time.Instant
import java.time.format.DateTimeFormatter

private val SYNC_TIME_FORMAT = DateTimeFormatter.ofPattern("HH:mm")

@Composable
fun MainScreen(
    state: AppPersistedState,
    isRefreshing: Boolean,
    canPinWidget: Boolean,
    onRefresh: () -> Unit,
    onPinWidget: () -> Unit,
    onToggleNotifications: () -> Unit,
    onSelectLocation: (String) -> Unit,
    onSetPrimaryLocation: (String) -> Unit,
    onSaveLocation: (SavedLocationProfile) -> Unit,
    onDeleteLocation: (String) -> Unit,
    onToggleOnlyRemaining: (Boolean) -> Unit,
    onDismissDiff: (String) -> Unit
) {
    var showAddDialog by remember { mutableStateOf(false) }
    var editingLocation by remember { mutableStateOf<SavedLocationProfile?>(null) }

    val now = KyivTime.now()
    val active = state.activeLocation
    val activeSnapshot = ScheduleEvaluator.evaluate(
        nowKyiv = now,
        subQueue = active.subQueue,
        schedulesByDate = state.schedulesMapFor(active.providerId)
    )
    val activeDiff = state.diffsByLocationId[active.id]

    Scaffold(
        containerColor = Color(0xFF111318)
    ) { innerPadding ->
        Column(
            modifier = Modifier
                .fillMaxSize()
                .padding(innerPadding)
                .verticalScroll(rememberScrollState())
                .padding(horizontal = 16.dp, vertical = 14.dp)
        ) {
            // Top bar
            Row(
                modifier = Modifier.fillMaxWidth(),
                verticalAlignment = Alignment.CenterVertically,
                horizontalArrangement = Arrangement.SpaceBetween
            ) {
                Column {
                    Text(
                        text = "⚡ ElectroWidget",
                        color = Color(0xFFF8FAFC),
                        fontSize = 20.sp,
                        fontWeight = FontWeight.Bold
                    )
                    Text(
                        text = "Вся Україна • 23 оператори",
                        color = Color(0xFF94A3B8),
                        fontSize = 11.sp
                    )
                }

                Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                    HeaderIconButton(
                        label = if (state.notificationsEnabled) "🔔" else "🔕",
                        active = state.notificationsEnabled,
                        onClick = onToggleNotifications
                    )
                    if (canPinWidget) {
                        HeaderIconButton(
                            label = "📌",
                            active = false,
                            onClick = onPinWidget
                        )
                    }
                    HeaderIconButton(
                        label = if (isRefreshing) "…" else "↻",
                        active = false,
                        onClick = { if (!isRefreshing) onRefresh() }
                    )
                }
            }

            Spacer(modifier = Modifier.height(14.dp))

            // Saved Locations Horizontal Strip
            Row(
                modifier = Modifier
                    .fillMaxWidth()
                    .horizontalScroll(rememberScrollState()),
                horizontalArrangement = Arrangement.spacedBy(8.dp),
                verticalAlignment = Alignment.CenterVertically
            ) {
                state.savedLocations.forEach { loc ->
                    val locSnap = ScheduleEvaluator.evaluate(
                        nowKyiv = now,
                        subQueue = loc.subQueue,
                        schedulesByDate = state.schedulesMapFor(loc.providerId)
                    )
                    LocationChip(
                        location = loc,
                        indicatorState = locSnap.indicatorState,
                        selected = loc.id == active.id,
                        onClick = { onSelectLocation(loc.id) }
                    )
                }

                // Add button
                Box(
                    modifier = Modifier
                        .clip(RoundedCornerShape(12.dp))
                        .background(Color(0xFF1E293B))
                        .border(1.dp, Color(0xFF334155), RoundedCornerShape(12.dp))
                        .clickable { showAddDialog = true }
                        .padding(horizontal = 12.dp, vertical = 9.dp)
                ) {
                    Text(
                        text = "+ Додати",
                        color = Color(0xFF93C5FD),
                        fontSize = 13.sp,
                        fontWeight = FontWeight.SemiBold
                    )
                }
            }

            Spacer(modifier = Modifier.height(14.dp))

            // Status Hero Card
            StatusHeroCard(
                location = active,
                snapshot = activeSnapshot,
                lastSyncEpochMs = state.lastSyncEpochMs,
                lastError = state.lastError,
                isRefreshing = isRefreshing,
                canDelete = state.savedLocations.size > 1,
                onMakePrimary = { onSetPrimaryLocation(active.id) },
                onEdit = { editingLocation = active },
                onDelete = { onDeleteLocation(active.id) }
            )

            // Diff banner if schedule changed today
            if (activeDiff != null) {
                Spacer(modifier = Modifier.height(10.dp))
                DiffBanner(diff = activeDiff, onDismiss = { onDismissDiff(active.id) })
            }

            Spacer(modifier = Modifier.height(14.dp))

            // Today's Schedule Card
            ScheduleCard(
                title = "Графік на сьогодні",
                intervals = if (state.showOnlyRemainingToday) {
                    activeSnapshot.todayIntervals.filter { it.state != IntervalProgressState.PAST }
                } else {
                    activeSnapshot.todayIntervals
                },
                hasSchedule = activeSnapshot.hasTodaySchedule,
                isEmergency = activeSnapshot.isEmergencyShutdown,
                emptyMessage = if (state.showOnlyRemainingToday && activeSnapshot.todayIntervals.isNotEmpty()) {
                    "На залишок доби відключень немає"
                } else {
                    "Відключень на сьогодні не заплановано"
                },
                headerRight = {
                    Row(
                        modifier = Modifier
                            .clip(RoundedCornerShape(8.dp))
                            .background(Color(0xFF141820))
                            .padding(2.dp)
                    ) {
                        ToggleTab(
                            text = "Весь день",
                            selected = !state.showOnlyRemainingToday,
                            onClick = { onToggleOnlyRemaining(false) }
                        )
                        ToggleTab(
                            text = "Залишок",
                            selected = state.showOnlyRemainingToday,
                            onClick = { onToggleOnlyRemaining(true) }
                        )
                    }
                }
            )

            // Tomorrow's Schedule Card
            if (activeSnapshot.hasTomorrowSchedule) {
                Spacer(modifier = Modifier.height(12.dp))
                ScheduleCard(
                    title = "Графік на завтра",
                    intervals = activeSnapshot.tomorrowIntervals,
                    hasSchedule = true,
                    isEmergency = false,
                    emptyMessage = "На завтра відключень не заплановано",
                    headerRight = null
                )
            }

            if (canPinWidget) {
                Spacer(modifier = Modifier.height(14.dp))
                Box(
                    modifier = Modifier
                        .fillMaxWidth()
                        .clip(RoundedCornerShape(14.dp))
                        .background(Color(0xFF1B2436))
                        .border(1.dp, Color(0xFF2B3E63), RoundedCornerShape(14.dp))
                        .clickable(onClick = onPinWidget)
                        .padding(14.dp)
                ) {
                    Text(
                        text = "📌 Додати віджет на робочий стіл телефону",
                        color = Color(0xFF93C5FD),
                        fontSize = 13.sp,
                        fontWeight = FontWeight.SemiBold
                    )
                }
            }

            Spacer(modifier = Modifier.height(20.dp))
        }
    }

    if (showAddDialog) {
        LocationEditorDialog(
            initial = null,
            onDismiss = { showAddDialog = false },
            onSave = { profile ->
                showAddDialog = false
                onSaveLocation(profile)
            }
        )
    }

    val editTarget = editingLocation
    if (editTarget != null) {
        LocationEditorDialog(
            initial = editTarget,
            onDismiss = { editingLocation = null },
            onSave = { profile ->
                editingLocation = null
                onSaveLocation(profile)
            }
        )
    }
}

@Composable
private fun StatusHeroCard(
    location: SavedLocationProfile,
    snapshot: PowerStatusSnapshot,
    lastSyncEpochMs: Long?,
    lastError: String?,
    isRefreshing: Boolean,
    canDelete: Boolean,
    onMakePrimary: () -> Unit,
    onEdit: () -> Unit,
    onDelete: () -> Unit
) {
    val indicatorColor = indicatorColorFor(snapshot.indicatorState)

    Column(
        modifier = Modifier
            .fillMaxWidth()
            .clip(RoundedCornerShape(18.dp))
            .background(Color(0xFF1D2027))
            .border(1.dp, Color(0xFF2C313C), RoundedCornerShape(18.dp))
            .padding(16.dp)
    ) {
        Row(
            modifier = Modifier.fillMaxWidth(),
            verticalAlignment = Alignment.CenterVertically
        ) {
            Box(
                modifier = Modifier
                    .size(16.dp)
                    .clip(CircleShape)
                    .background(indicatorColor)
            )
            Spacer(modifier = Modifier.width(10.dp))
            Column(modifier = Modifier.weight(1f)) {
                Text(
                    text = snapshot.headline,
                    color = Color(0xFFF8FAFC),
                    fontSize = 22.sp,
                    fontWeight = FontWeight.Bold
                )
                Text(
                    text = snapshot.subtitle,
                    color = Color(0xFFCBD5E1),
                    fontSize = 14.sp
                )
            }
            if (isRefreshing) {
                CircularProgressIndicator(
                    modifier = Modifier.size(20.dp),
                    strokeWidth = 2.dp,
                    color = Color(0xFF60A5FA)
                )
            }
        }

        Spacer(modifier = Modifier.height(12.dp))

        Text(
            text = location.headerTitle,
            color = Color(0xFF93C5FD),
            fontSize = 13.sp,
            fontWeight = FontWeight.SemiBold,
            maxLines = 2,
            overflow = TextOverflow.Ellipsis
        )
        Text(
            text = "${location.region.displayName} • ${location.region.operatorName}",
            color = Color(0xFF94A3B8),
            fontSize = 11.sp
        )

        val syncText = lastSyncEpochMs?.let {
            val zdt = Instant.ofEpochMilli(it).atZone(KyivTime.ZONE)
            "Оновлено о ${SYNC_TIME_FORMAT.format(zdt)}"
        } ?: "Очікування оновлення..."

        Spacer(modifier = Modifier.height(6.dp))
        Text(
            text = if (lastError != null) "$syncText • ⚠ $lastError" else syncText,
            color = if (lastError != null) Color(0xFFFBBF24) else Color(0xFF64748B),
            fontSize = 11.sp
        )

        Spacer(modifier = Modifier.height(12.dp))

        // Action pills for current location
        Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            if (!location.isPrimary) {
                ActionChip(text = "★ Основна", onClick = onMakePrimary)
            } else {
                Box(
                    modifier = Modifier
                        .clip(RoundedCornerShape(8.dp))
                        .background(Color(0xFF1F2A1F))
                        .padding(horizontal = 9.dp, vertical = 5.dp)
                ) {
                    Text("★ Основна", color = Color(0xFF86EFAC), fontSize = 11.sp, fontWeight = FontWeight.Medium)
                }
            }
            ActionChip(text = "✎ Змінити", onClick = onEdit)
            if (canDelete) {
                ActionChip(text = "✕ Видалити", textColor = Color(0xFFFCA5A5), onClick = onDelete)
            }
        }
    }
}

@Composable
private fun DiffBanner(diff: StoredDiff, onDismiss: () -> Unit) {
    val (bg, border, titleColor) = when (diff.toSeverity()) {
        ScheduleChangeSeverity.IMPROVED -> Triple(Color(0xFF14291E), Color(0xFF166534), Color(0xFF86EFAC))
        ScheduleChangeSeverity.WORSENED -> Triple(Color(0xFF2E1818), Color(0xFF991B1B), Color(0xFFFCA5A5))
        else -> Triple(Color(0xFF2A2315), Color(0xFF854D0E), Color(0xFFFDE047))
    }

    Row(
        modifier = Modifier
            .fillMaxWidth()
            .clip(RoundedCornerShape(12.dp))
            .background(bg)
            .border(1.dp, border, RoundedCornerShape(12.dp))
            .padding(12.dp),
        verticalAlignment = Alignment.Top
    ) {
        Column(modifier = Modifier.weight(1f)) {
            Text(text = diff.headline, color = titleColor, fontSize = 13.sp, fontWeight = FontWeight.SemiBold)
            if (diff.details.isNotBlank()) {
                Spacer(modifier = Modifier.height(2.dp))
                Text(text = diff.details, color = Color(0xFFE2E8F0), fontSize = 11.sp)
            }
        }
        Spacer(modifier = Modifier.width(8.dp))
        Text(
            text = "✕",
            color = Color(0xFF94A3B8),
            fontSize = 14.sp,
            modifier = Modifier
                .clickable(onClick = onDismiss)
                .padding(4.dp)
        )
    }
}

@Composable
private fun ScheduleCard(
    title: String,
    intervals: List<ScheduleIntervalView>,
    hasSchedule: Boolean,
    isEmergency: Boolean,
    emptyMessage: String,
    headerRight: (@Composable () -> Unit)?
) {
    Column(
        modifier = Modifier
            .fillMaxWidth()
            .clip(RoundedCornerShape(16.dp))
            .background(Color(0xFF1D2027))
            .border(1.dp, Color(0xFF2C313C), RoundedCornerShape(16.dp))
            .padding(14.dp)
    ) {
        Row(
            modifier = Modifier.fillMaxWidth(),
            verticalAlignment = Alignment.CenterVertically,
            horizontalArrangement = Arrangement.SpaceBetween
        ) {
            Text(
                text = title,
                color = Color(0xFFF8FAFC),
                fontSize = 15.sp,
                fontWeight = FontWeight.SemiBold
            )
            headerRight?.invoke()
        }

        Spacer(modifier = Modifier.height(10.dp))

        when {
            !hasSchedule -> {
                Text("Дані ще не опубліковані", color = Color(0xFF94A3B8), fontSize = 13.sp)
            }
            isEmergency -> {
                Text(
                    "Застосовано екстрені відключення. Стабілізаційні графіки тимчасово не діють.",
                    color = Color(0xFFFBBF24),
                    fontSize = 13.sp
                )
            }
            intervals.isEmpty() -> {
                Text(emptyMessage, color = Color(0xFF86EFAC), fontSize = 13.sp)
            }
            else -> {
                Column(verticalArrangement = Arrangement.spacedBy(6.dp)) {
                    intervals.forEach { item ->
                        val (bg, textColor, badge) = when (item.state) {
                            IntervalProgressState.CURRENT -> Triple(Color(0xFF3B1D22), Color(0xFFFCA5A5), "ЗАРАЗ")
                            IntervalProgressState.FUTURE -> Triple(Color(0xFF252A35), Color(0xFFF1F5F9), null)
                            IntervalProgressState.PAST -> Triple(Color(0xFF171A21), Color(0xFF64748B), "минуло")
                        }
                        Row(
                            modifier = Modifier
                                .fillMaxWidth()
                                .clip(RoundedCornerShape(10.dp))
                                .background(bg)
                                .padding(horizontal = 12.dp, vertical = 9.dp),
                            horizontalArrangement = Arrangement.SpaceBetween,
                            verticalAlignment = Alignment.CenterVertically
                        ) {
                            Text(
                                text = item.interval.format(),
                                color = textColor,
                                fontSize = 14.sp,
                                fontWeight = if (item.state == IntervalProgressState.CURRENT) FontWeight.Bold else FontWeight.Medium
                            )
                            val dur = ScheduleEvaluator.formatCountdown(item.interval.durationMinutes)
                            Text(
                                text = if (badge != null) "$badge • $dur" else dur,
                                color = if (item.state == IntervalProgressState.CURRENT) Color(0xFFF87171) else Color(0xFF94A3B8),
                                fontSize = 12.sp
                            )
                        }
                    }
                }
            }
        }
    }
}

@Composable
private fun LocationChip(
    location: SavedLocationProfile,
    indicatorState: PowerIndicatorState,
    selected: Boolean,
    onClick: () -> Unit
) {
    Row(
        modifier = Modifier
            .clip(RoundedCornerShape(12.dp))
            .background(if (selected) Color(0xFF253247) else Color(0xFF1D2027))
            .border(
                width = 1.dp,
                color = if (selected) Color(0xFF60A5FA) else Color(0xFF2C313C),
                shape = RoundedCornerShape(12.dp)
            )
            .clickable(onClick = onClick)
            .padding(horizontal = 11.dp, vertical = 9.dp),
        verticalAlignment = Alignment.CenterVertically
    ) {
        Box(
            modifier = Modifier
                .size(8.dp)
                .clip(CircleShape)
                .background(indicatorColorFor(indicatorState))
        )
        Spacer(modifier = Modifier.width(7.dp))
        Text(
            text = if (location.isPrimary) "★ ${location.chipTitle}" else location.chipTitle,
            color = if (selected) Color(0xFFF8FAFC) else Color(0xFFCBD5E1),
            fontSize = 13.sp,
            fontWeight = if (selected) FontWeight.SemiBold else FontWeight.Normal,
            maxLines = 1
        )
    }
}

@Composable
private fun HeaderIconButton(
    label: String,
    active: Boolean,
    onClick: () -> Unit
) {
    Box(
        modifier = Modifier
            .size(38.dp)
            .clip(RoundedCornerShape(11.dp))
            .background(if (active) Color(0xFF1E3A5F) else Color(0xFF1D2027))
            .border(1.dp, if (active) Color(0xFF3B82F6) else Color(0xFF2C313C), RoundedCornerShape(11.dp))
            .clickable(onClick = onClick),
        contentAlignment = Alignment.Center
    ) {
        Text(text = label, color = Color(0xFFF8FAFC), fontSize = 16.sp)
    }
}

@Composable
private fun ActionChip(
    text: String,
    textColor: Color = Color(0xFFCBD5E1),
    onClick: () -> Unit
) {
    Box(
        modifier = Modifier
            .clip(RoundedCornerShape(8.dp))
            .background(Color(0xFF252A35))
            .clickable(onClick = onClick)
            .padding(horizontal = 10.dp, vertical = 5.dp)
    ) {
        Text(text = text, color = textColor, fontSize = 11.sp, fontWeight = FontWeight.Medium)
    }
}

@Composable
private fun ToggleTab(
    text: String,
    selected: Boolean,
    onClick: () -> Unit
) {
    Box(
        modifier = Modifier
            .clip(RoundedCornerShape(6.dp))
            .background(if (selected) Color(0xFF2563EB) else Color.Transparent)
            .clickable(onClick = onClick)
            .padding(horizontal = 8.dp, vertical = 4.dp)
    ) {
        Text(
            text = text,
            color = if (selected) Color.White else Color(0xFF94A3B8),
            fontSize = 11.sp,
            fontWeight = if (selected) FontWeight.SemiBold else FontWeight.Normal
        )
    }
}

private fun indicatorColorFor(state: PowerIndicatorState): Color = when (state) {
    PowerIndicatorState.POWER_ON -> Color(0xFF22C55E)
    PowerIndicatorState.OUTAGE_SOON -> Color(0xFFF59E0B)
    PowerIndicatorState.POWER_OFF -> Color(0xFFEF4444)
    PowerIndicatorState.UNKNOWN -> Color(0xFF64748B)
}
