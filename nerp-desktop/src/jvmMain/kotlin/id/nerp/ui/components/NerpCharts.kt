package id.nerp.ui.components

import androidx.compose.foundation.Canvas
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.geometry.CornerRadius
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.geometry.Size
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import id.nerp.ui.theme.NerpNumberStyle
import id.nerp.ui.theme.NerpPalette
import id.nerp.ui.theme.NerpShapes
import id.nerp.ui.theme.NerpSpace
import id.nerp.ui.theme.NerpThemeTokens

data class ChartBarPoint(
    val label: String,
    val primaryValue: Double,
    val secondaryValue: Double = 0.0,
)

/**
 * Grafik Batang Berpasangan (Penjualan vs Gross Profit) berbasis Compose Canvas.
 * Menggunakan palet korporat NERP (Deep Navy / Light Blue + Emerald Green) yang adaptif Light & Dark Mode.
 */
@Composable
fun NerpTrendBarChart(
    title: String,
    primaryLabel: String,
    secondaryLabel: String,
    points: List<ChartBarPoint>,
    modifier: Modifier = Modifier,
) {
    val tokens = NerpThemeTokens.colors
    val primaryColor = MaterialTheme.colorScheme.primary
    val secondaryColor = NerpPalette.Success
    val gridColor = tokens.border

    NerpCard(modifier) {
        Column(Modifier.padding(NerpSpace.md), verticalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
            Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween, verticalAlignment = Alignment.CenterVertically) {
                Text(title, style = MaterialTheme.typography.titleMedium, fontWeight = FontWeight.SemiBold)
                Row(horizontalArrangement = Arrangement.spacedBy(NerpSpace.md), verticalAlignment = Alignment.CenterVertically) {
                    ChartLegendDot(primaryColor, primaryLabel)
                    ChartLegendDot(secondaryColor, secondaryLabel)
                }
            }

            if (points.isEmpty()) {
                Box(Modifier.fillMaxWidth().height(160.dp), contentAlignment = Alignment.Center) {
                    Text("Belum ada data transaksi pada rentang periode ini.", style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                }
            } else {
                val maxVal = points.maxOf { maxOf(it.primaryValue, it.secondaryValue) }.coerceAtLeast(1.0)
                Canvas(modifier = Modifier.fillMaxWidth().height(170.dp)) {
                    val h = size.height
                    val w = size.width
                    // 4 horizontal gridlines
                    for (i in 0..3) {
                        val y = h * i / 3f
                        drawLine(gridColor, Offset(0f, y), Offset(w, y), strokeWidth = 1f)
                    }
                    val slotW = w / points.size
                    val barW = (slotW * 0.34f).coerceIn(8f, 36f)
                    val gap = 4f
                    points.forEachIndexed { idx, pt ->
                        val centerX = slotW * idx + slotW / 2f
                        val h1 = ((pt.primaryValue / maxVal) * (h - 8f)).toFloat().coerceAtLeast(2f)
                        val h2 = ((pt.secondaryValue / maxVal) * (h - 8f)).toFloat().coerceAtLeast(0f)

                        drawRoundRect(
                            color = primaryColor,
                            topLeft = Offset(centerX - barW - gap / 2f, h - h1),
                            size = Size(barW, h1),
                            cornerRadius = CornerRadius(4f, 4f),
                        )
                        if (h2 > 0f) {
                            drawRoundRect(
                                color = secondaryColor,
                                topLeft = Offset(centerX + gap / 2f, h - h2),
                                size = Size(barW, h2),
                                cornerRadius = CornerRadius(4f, 4f),
                            )
                        }
                    }
                }
                Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceAround) {
                    points.forEach { pt ->
                        Text(
                            text = pt.label,
                            style = MaterialTheme.typography.labelSmall,
                            color = MaterialTheme.colorScheme.onSurfaceVariant,
                            maxLines = 1,
                            overflow = TextOverflow.Ellipsis,
                        )
                    }
                }
            }
        }
    }
}

@Composable
fun NerpHorizontalBarChart(
    title: String,
    items: List<Pair<String, Pair<Double, String>>>,
    accentColor: Color = NerpPalette.Orange500,
    modifier: Modifier = Modifier,
) {
    val tokens = NerpThemeTokens.colors
    NerpCard(modifier) {
        Column(Modifier.padding(NerpSpace.md), verticalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
            Text(title, style = MaterialTheme.typography.titleMedium, fontWeight = FontWeight.SemiBold)
            if (items.isEmpty()) {
                Text("Belum ada data pada periode terpilih.", style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
            } else {
                val maxVal = items.maxOf { it.second.first }.coerceAtLeast(1.0)
                items.take(7).forEach { (label, pair) ->
                    val ratio = (pair.first / maxVal).toFloat().coerceIn(0.02f, 1f)
                    Column(verticalArrangement = Arrangement.spacedBy(3.dp)) {
                        Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween) {
                            Text(label, Modifier.weight(1f), style = MaterialTheme.typography.bodySmall, maxLines = 1, overflow = TextOverflow.Ellipsis)
                            Spacer(Modifier.width(8.dp))
                            Text(pair.second, style = NerpNumberStyle, fontWeight = FontWeight.SemiBold)
                        }
                        Box(Modifier.fillMaxWidth().height(8.dp).clip(NerpShapes.control).background(tokens.border)) {
                            Box(Modifier.fillMaxWidth(ratio).height(8.dp).clip(NerpShapes.control).background(accentColor))
                        }
                    }
                }
            }
        }
    }
}

@Composable
fun NerpTargetProgressBar(
    label: String,
    actualText: String,
    targetText: String,
    percentValue: Double,
    modifier: Modifier = Modifier,
) {
    val tokens = NerpThemeTokens.colors
    val ratio = (percentValue / 100.0).toFloat().coerceIn(0f, 1f)
    val barColor = if (percentValue >= 100.0) NerpPalette.Success else NerpPalette.Orange500

    NerpCard(modifier) {
        Column(Modifier.padding(NerpSpace.md), verticalArrangement = Arrangement.spacedBy(6.dp)) {
            Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween) {
                Text(label, style = MaterialTheme.typography.titleSmall, fontWeight = FontWeight.SemiBold)
                Text("${"%.2f".format(percentValue)}%", style = NerpNumberStyle, color = barColor, fontWeight = FontWeight.Bold)
            }
            Box(Modifier.fillMaxWidth().height(10.dp).clip(NerpShapes.control).background(tokens.border)) {
                Box(Modifier.fillMaxWidth(ratio).height(10.dp).clip(NerpShapes.control).background(barColor))
            }
            Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween) {
                Text("Realisasi: $actualText", style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                Text("Target: $targetText", style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
            }
        }
    }
}

@Composable
private fun ChartLegendDot(color: Color, label: String) {
    Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(6.dp)) {
        Box(Modifier.size(10.dp).clip(CircleShape).background(color))
        Text(label, style = MaterialTheme.typography.labelSmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
    }
}
