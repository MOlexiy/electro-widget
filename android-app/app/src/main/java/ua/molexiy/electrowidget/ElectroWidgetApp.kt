package ua.molexiy.electrowidget

import android.app.Application
import ua.molexiy.electrowidget.worker.NotificationHelper
import ua.molexiy.electrowidget.worker.ScheduleSyncWorker

class ElectroWidgetApp : Application() {
    override fun onCreate() {
        super.onCreate()
        NotificationHelper.ensureChannel(this)
        ScheduleSyncWorker.schedulePeriodicSync(this)
    }
}
