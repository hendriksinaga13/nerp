package id.nerp.sfa.sync

import android.content.Context
import androidx.work.BackoffPolicy
import androidx.work.Constraints
import androidx.work.CoroutineWorker
import androidx.work.ExistingWorkPolicy
import androidx.work.NetworkType
import androidx.work.OneTimeWorkRequestBuilder
import androidx.work.WorkManager
import androidx.work.WorkerParameters
import id.nerp.sfa.data.local.SecureSessionStore
import id.nerp.sfa.data.local.SfaDatabase
import java.util.concurrent.TimeUnit

/**
 * Battery-aware background sync worker using AndroidX WorkManager.
 * Automatically drains the Room outbox queue when NetworkType.CONNECTED becomes available
 * and cancels scheduled background sync immediately on 401 device revocation (BUG-P1-42).
 */
class SfaSyncWorker(
    appContext: Context,
    params: WorkerParameters
) : CoroutineWorker(appContext, params) {

    override suspend fun doWork(): Result {
        val db = SfaDatabase.getInstance(applicationContext)
        val sessionStore = SecureSessionStore(applicationContext)
        val repo = SfaRepository(db.sfaDao(), sessionStore)

        return when (repo.syncPendingBatch()) {
            is SyncBatchOutcome.Success -> Result.success()
            is SyncBatchOutcome.SessionRevoked -> {
                cancelScheduledSync(applicationContext)
                Result.failure()
            }
            is SyncBatchOutcome.Failure -> Result.retry()
        }
    }

    companion object {
        private const val UNIQUE_WORK_NAME = "nerp_sfa_outbox_sync"

        fun scheduleWhenOnline(context: Context) {
            val constraints = Constraints.Builder()
                .setRequiredNetworkType(NetworkType.CONNECTED)
                .build()

            val request = OneTimeWorkRequestBuilder<SfaSyncWorker>()
                .setConstraints(constraints)
                .setBackoffCriteria(BackoffPolicy.EXPONENTIAL, 30, TimeUnit.SECONDS)
                .build()

            WorkManager.getInstance(context.applicationContext)
                .enqueueUniqueWork(UNIQUE_WORK_NAME, ExistingWorkPolicy.KEEP, request)
        }

        fun cancelScheduledSync(context: Context) {
            WorkManager.getInstance(context.applicationContext)
                .cancelUniqueWork(UNIQUE_WORK_NAME)
        }
    }
}
