package ua.molexiy.electrowidget.ui

import android.Manifest
import android.appwidget.AppWidgetManager
import android.content.ComponentName
import android.os.Build
import android.os.Bundle
import android.widget.Toast
import androidx.activity.ComponentActivity
import androidx.activity.compose.setContent
import androidx.activity.result.contract.ActivityResultContracts
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.darkColorScheme
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.setValue
import androidx.lifecycle.lifecycleScope
import kotlinx.coroutines.launch
import ua.molexiy.electrowidget.data.AppPersistedState
import ua.molexiy.electrowidget.data.ElectroRepository
import ua.molexiy.electrowidget.widget.ElectroGlanceWidget
import ua.molexiy.electrowidget.widget.ElectroWidgetReceiver
import ua.molexiy.electrowidget.worker.NotificationHelper

class MainActivity : ComponentActivity() {

    private lateinit var repository: ElectroRepository

    private val notificationPermissionLauncher = registerForActivityResult(
        ActivityResultContracts.RequestPermission()
    ) { granted ->
        lifecycleScope.launch {
            repository.preferences.setNotificationsEnabled(granted)
            val msg = if (granted) "Сповіщення про зміни увімкнено" else "Дозвіл на сповіщення не надано"
            Toast.makeText(this@MainActivity, msg, Toast.LENGTH_SHORT).show()
        }
    }

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        repository = ElectroRepository(applicationContext)

        val appWidgetManager = AppWidgetManager.getInstance(this)
        val canPin = Build.VERSION.SDK_INT >= Build.VERSION_CODES.O &&
            appWidgetManager.isRequestPinAppWidgetSupported

        setContent {
            MaterialTheme(colorScheme = darkColorScheme()) {
                val scope = rememberCoroutineScope()
                val state by repository.preferences.stateFlow.collectAsState(initial = AppPersistedState())
                var isRefreshing by remember { mutableStateOf(false) }

                fun triggerRefresh() {
                    if (isRefreshing) return
                    scope.launch {
                        isRefreshing = true
                        repository.refreshAll(notifyOnChanges = false)
                        isRefreshing = false
                    }
                }

                LaunchedEffect(Unit) {
                    triggerRefresh()
                }

                MainScreen(
                    state = state,
                    isRefreshing = isRefreshing,
                    canPinWidget = canPin,
                    onRefresh = { triggerRefresh() },
                    onPinWidget = { pinHomeScreenWidget() },
                    onToggleNotifications = {
                        if (!state.notificationsEnabled) {
                            if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU &&
                                !NotificationHelper.hasNotificationPermission(this)
                            ) {
                                notificationPermissionLauncher.launch(Manifest.permission.POST_NOTIFICATIONS)
                            } else {
                                scope.launch {
                                    repository.preferences.setNotificationsEnabled(true)
                                    Toast.makeText(this@MainActivity, "Сповіщення увімкнено", Toast.LENGTH_SHORT).show()
                                }
                            }
                        } else {
                            scope.launch {
                                repository.preferences.setNotificationsEnabled(false)
                                Toast.makeText(this@MainActivity, "Сповіщення вимкнено", Toast.LENGTH_SHORT).show()
                            }
                        }
                    },
                    onSelectLocation = { id ->
                        scope.launch {
                            repository.preferences.activateLocation(id)
                            ElectroGlanceWidget.updateAllWidgets(applicationContext)
                        }
                    },
                    onSetPrimaryLocation = { id ->
                        scope.launch {
                            repository.preferences.setPrimaryLocation(id)
                            ElectroGlanceWidget.updateAllWidgets(applicationContext)
                        }
                    },
                    onSaveLocation = { profile ->
                        scope.launch {
                            repository.preferences.upsertLocation(profile, activateIfNew = false)
                            triggerRefresh()
                        }
                    },
                    onDeleteLocation = { id ->
                        scope.launch {
                            repository.preferences.removeLocation(id)
                            ElectroGlanceWidget.updateAllWidgets(applicationContext)
                        }
                    },
                    onToggleOnlyRemaining = { onlyRemaining ->
                        scope.launch {
                            repository.preferences.setShowOnlyRemainingToday(onlyRemaining)
                        }
                    },
                    onDismissDiff = { id ->
                        scope.launch {
                            repository.preferences.dismissDiff(id)
                        }
                    }
                )
            }
        }
    }

    private fun pinHomeScreenWidget() {
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.O) {
            val appWidgetManager = AppWidgetManager.getInstance(this)
            val provider = ComponentName(this, ElectroWidgetReceiver::class.java)
            if (appWidgetManager.isRequestPinAppWidgetSupported) {
                appWidgetManager.requestPinAppWidget(provider, null, null)
            } else {
                Toast.makeText(this, "Додайте віджет ElectroWidget через меню віджетів", Toast.LENGTH_LONG).show()
            }
        }
    }
}
