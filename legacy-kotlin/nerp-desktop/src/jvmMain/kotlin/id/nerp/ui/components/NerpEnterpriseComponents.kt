package id.nerp.ui.components

import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.RowScope
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import id.nerp.ui.theme.NerpShapes
import id.nerp.ui.theme.NerpSpace
import id.nerp.ui.theme.NerpThemeTokens

enum class BadgeTone { Success, Warning, Danger, Info, Neutral }

@Composable
fun NerpStatusBadge(
    label: String,
    tone: BadgeTone,
    modifier: Modifier = Modifier,
) {
    val tokens = NerpThemeTokens.colors
    val (bg, fg) = when (tone) {
        BadgeTone.Success -> tokens.successBg to tokens.success
        BadgeTone.Warning -> tokens.warningBg to tokens.warning
        BadgeTone.Danger -> tokens.dangerBg to tokens.danger
        BadgeTone.Info -> tokens.infoBg to tokens.info
        BadgeTone.Neutral -> MaterialTheme.colorScheme.surfaceVariant to MaterialTheme.colorScheme.onSurfaceVariant
    }
    Box(
        modifier = modifier
            .clip(NerpShapes.pill)
            .background(bg)
            .padding(horizontal = 10.dp, vertical = 3.dp),
    ) {
        Text(
            text = label,
            style = MaterialTheme.typography.labelMedium,
            color = fg,
            fontWeight = FontWeight.SemiBold,
        )
    }
}

@Composable
fun NerpCard(
    modifier: Modifier = Modifier,
    content: @Composable () -> Unit,
) {
    val tokens = NerpThemeTokens.colors
    Surface(
        modifier = modifier,
        shape = NerpShapes.card,
        color = MaterialTheme.colorScheme.surface,
        border = BorderStroke(1.dp, tokens.border),
    ) {
        content()
    }
}

@Composable
fun NerpEmptyState(
    icon: NerpIcon,
    title: String,
    subtitle: String,
    actionLabel: String? = null,
    onAction: (() -> Unit)? = null,
    modifier: Modifier = Modifier,
) {
    Column(
        modifier = modifier.fillMaxWidth().padding(NerpSpace.xxl),
        horizontalAlignment = Alignment.CenterHorizontally,
        verticalArrangement = Arrangement.spacedBy(NerpSpace.sm),
    ) {
        NerpIconView(icon, size = 36.dp, tint = MaterialTheme.colorScheme.onSurfaceVariant)
        Text(title, style = MaterialTheme.typography.titleMedium, color = MaterialTheme.colorScheme.onSurface)
        Text(subtitle, style = MaterialTheme.typography.bodyMedium, color = MaterialTheme.colorScheme.onSurfaceVariant)
        if (actionLabel != null && onAction != null) {
            Spacer(Modifier.height(NerpSpace.sm))
            NerpButton(actionLabel, onClick = onAction, kind = ButtonKind.Primary)
        }
    }
}

@Composable
fun NerpErrorBanner(
    message: String,
    onRetry: (() -> Unit)? = null,
    modifier: Modifier = Modifier,
) {
    val tokens = NerpThemeTokens.colors
    Row(
        modifier = modifier
            .fillMaxWidth()
            .clip(NerpShapes.control)
            .background(tokens.dangerBg)
            .border(1.dp, tokens.danger.copy(alpha = 0.35f), NerpShapes.control)
            .padding(horizontal = NerpSpace.md, vertical = NerpSpace.sm),
        verticalAlignment = Alignment.CenterVertically,
        horizontalArrangement = Arrangement.spacedBy(NerpSpace.sm),
    ) {
        NerpIconView(NerpIcon.Peringatan, size = 18.dp, tint = tokens.danger)
        Text(
            text = message,
            style = MaterialTheme.typography.bodyMedium,
            color = tokens.danger,
            modifier = Modifier.weight(1f),
        )
        if (onRetry != null) {
            NerpButton("Coba Lagi", onClick = onRetry, kind = ButtonKind.Ghost, size = ButtonSize.Small)
        }
    }
}

/**
 * Virtualized enterprise data grid berbasis LazyColumn dengan sticky header,
 * skeleton state, empty state, dan footer pagination server-side.
 */
@Composable
fun <T> NerpDataGrid(
    items: List<T>,
    loading: Boolean,
    emptyTitle: String,
    emptySubtitle: String,
    page: Int,
    totalPages: Int,
    totalItems: Long,
    onPageChange: (Int) -> Unit,
    modifier: Modifier = Modifier,
    header: @Composable RowScope.() -> Unit,
    rowContent: @Composable RowScope.(T) -> Unit,
) {
    val tokens = NerpThemeTokens.colors
    NerpCard(modifier = modifier.fillMaxWidth()) {
        Column(Modifier.fillMaxWidth()) {
            // Sticky Table Header
            Row(
                modifier = Modifier
                    .fillMaxWidth()
                    .background(tokens.tableHeaderBg)
                    .padding(horizontal = NerpSpace.lg, vertical = NerpSpace.md),
                verticalAlignment = Alignment.CenterVertically,
                content = header,
            )
            HorizontalDivider(color = tokens.border)

            when {
                loading -> {
                    NerpTableSkeleton(
                        rows = 6,
                        modifier = Modifier.fillMaxWidth().padding(NerpSpace.lg),
                    )
                }
                items.isEmpty() -> {
                    NerpEmptyState(
                        icon = NerpIcon.Cari,
                        title = emptyTitle,
                        subtitle = emptySubtitle,
                    )
                }
                else -> {
                    LazyColumn(modifier = Modifier.fillMaxWidth().weight(1f, fill = false)) {
                        items(items) { item ->
                            Row(
                                modifier = Modifier
                                    .fillMaxWidth()
                                    .padding(horizontal = NerpSpace.lg, vertical = NerpSpace.md),
                                verticalAlignment = Alignment.CenterVertically,
                                content = { rowContent(item) },
                            )
                            HorizontalDivider(color = tokens.border.copy(alpha = 0.6f))
                        }
                    }
                }
            }

            // Server-side Pagination Bar
            HorizontalDivider(color = tokens.border)
            Row(
                modifier = Modifier
                    .fillMaxWidth()
                    .background(tokens.tableHeaderBg)
                    .padding(horizontal = NerpSpace.lg, vertical = NerpSpace.sm),
                verticalAlignment = Alignment.CenterVertically,
                horizontalArrangement = Arrangement.SpaceBetween,
            ) {
                Text(
                    text = "Total $totalItems data • Halaman $page dari ${totalPages.coerceAtLeast(1)}",
                    style = MaterialTheme.typography.bodySmall,
                    color = MaterialTheme.colorScheme.onSurfaceVariant,
                )
                Row(horizontalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                    NerpButton(
                        text = "Sebelumnya",
                        onClick = { onPageChange((page - 1).coerceAtLeast(1)) },
                        kind = ButtonKind.Secondary,
                        size = ButtonSize.Small,
                        enabled = page > 1 && !loading,
                    )
                    NerpButton(
                        text = "Berikutnya",
                        onClick = { onPageChange(page + 1) },
                        kind = ButtonKind.Secondary,
                        size = ButtonSize.Small,
                        enabled = page < totalPages && !loading,
                    )
                }
            }
        }
    }
}
