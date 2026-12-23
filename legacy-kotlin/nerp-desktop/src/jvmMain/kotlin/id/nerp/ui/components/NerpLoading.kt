package id.nerp.ui.components

import androidx.compose.animation.core.FastOutSlowInEasing
import androidx.compose.animation.core.LinearEasing
import androidx.compose.animation.core.RepeatMode
import androidx.compose.animation.core.animateFloat
import androidx.compose.animation.core.animateFloatAsState
import androidx.compose.animation.core.infiniteRepeatable
import androidx.compose.animation.core.rememberInfiniteTransition
import androidx.compose.animation.core.tween
import androidx.compose.foundation.Canvas
import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.focusable
import androidx.compose.foundation.interaction.MutableInteractionSource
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
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.remember
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.draw.drawBehind
import androidx.compose.ui.focus.FocusRequester
import androidx.compose.ui.focus.focusRequester
import androidx.compose.ui.geometry.CornerRadius
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.geometry.Size
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.Shape
import androidx.compose.ui.graphics.StrokeCap
import androidx.compose.ui.graphics.drawscope.Stroke
import androidx.compose.ui.graphics.drawscope.rotate
import androidx.compose.ui.input.key.onPreviewKeyEvent
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import id.nerp.ui.theme.NerpPalette
import id.nerp.ui.theme.NerpShapes
import id.nerp.ui.theme.NerpThemeTokens

/** Spinner bulat adaptif tema Terang & Gelap. */
@Composable
fun NerpSpinner(
    modifier: Modifier = Modifier,
    size: Dp = 24.dp,
    color: Color = MaterialTheme.colorScheme.primary,
    strokeWidth: Dp = size / 8,
) {
    val transition = rememberInfiniteTransition(label = "spinner")
    val rotation by transition.animateFloat(
        initialValue = 0f,
        targetValue = 360f,
        animationSpec = infiniteRepeatable(tween(1100, easing = LinearEasing)),
        label = "rotation",
    )
    val sweep by transition.animateFloat(
        initialValue = 40f,
        targetValue = 250f,
        animationSpec = infiniteRepeatable(tween(900, easing = FastOutSlowInEasing), RepeatMode.Reverse),
        label = "sweep",
    )
    Canvas(modifier.size(size)) {
        val stroke = strokeWidth.toPx()
        val topLeft = Offset(stroke / 2, stroke / 2)
        val arcSize = Size(this.size.width - stroke, this.size.height - stroke)
        drawArc(color.copy(alpha = 0.18f), 0f, 360f, false, topLeft, arcSize, style = Stroke(stroke))
        rotate(rotation) {
            drawArc(color, 0f, sweep, false, topLeft, arcSize, style = Stroke(stroke, cap = StrokeCap.Round))
        }
    }
}

/**
 * Progress bar (determinate 0f..1f atau indeterminate null) dengan ujung membulat konsisten.
 */
@Composable
fun NerpProgressBar(
    progress: Float?,
    modifier: Modifier = Modifier,
    height: Dp = 6.dp,
    track: Color = NerpThemeTokens.colors.progressTrack,
    color: Color = NerpThemeTokens.colors.accent,
) {
    val shown by animateFloatAsState(progress?.coerceIn(0f, 1f) ?: 0f, tween(300), label = "progress")
    val phase by rememberInfiniteTransition(label = "bar").animateFloat(
        initialValue = 0f,
        targetValue = 1f,
        animationSpec = infiniteRepeatable(tween(1300, easing = FastOutSlowInEasing)),
        label = "phase",
    )
    Canvas(
        modifier
            .fillMaxWidth()
            .height(height)
            .clip(RoundedCornerShape(height)),
    ) {
        val radius = CornerRadius(size.height / 2f, size.height / 2f)
        drawRoundRect(track, cornerRadius = radius)
        if (progress != null) {
            val w = size.width * shown
            if (w > 0f) {
                drawRoundRect(color, size = Size(w, size.height), cornerRadius = radius)
            }
        } else {
            val w = size.width * 0.35f
            val x = (size.width + w) * phase - w
            drawRoundRect(color, topLeft = Offset(x, 0f), size = Size(w, size.height), cornerRadius = radius)
        }
    }
}

/** Kotak shimmer pengganti konten saat data dimuat, adaptif Light & Dark Mode. */
@Composable
fun NerpSkeleton(modifier: Modifier = Modifier, shape: Shape = RoundedCornerShape(6.dp)) {
    val tokens = NerpThemeTokens.colors
    val sweep by rememberInfiniteTransition(label = "skeleton").animateFloat(
        initialValue = -1f,
        targetValue = 2f,
        animationSpec = infiniteRepeatable(tween(1400, easing = LinearEasing)),
        label = "sweep",
    )
    Box(
        modifier
            .clip(shape)
            .background(tokens.skeletonBase)
            .drawBehind {
                val w = size.width
                drawRect(
                    Brush.horizontalGradient(
                        colors = listOf(Color.Transparent, tokens.skeletonShimmer, Color.Transparent),
                        startX = w * sweep - w * 0.5f,
                        endX = w * sweep + w * 0.5f,
                    ),
                )
            },
    )
}

@Composable
fun NerpTableSkeleton(rows: Int = 8, modifier: Modifier = Modifier) {
    Column(modifier, verticalArrangement = Arrangement.spacedBy(10.dp)) {
        repeat(rows) {
            Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(12.dp)) {
                NerpSkeleton(Modifier.width(96.dp).height(16.dp))
                NerpSkeleton(Modifier.weight(1f).height(16.dp))
                NerpSkeleton(Modifier.width(84.dp).height(16.dp))
                NerpSkeleton(Modifier.width(120.dp).height(16.dp))
            }
        }
    }
}

/**
 * Lapisan penuh layar untuk proses kritis (posting faktur, tutup periode).
 * Memblokir klik pointer MAUPUN seluruh keyboard shortcut (Esc/Enter/Ctrl+S) agar tidak bocor.
 */
@Composable
fun NerpLoadingOverlay(
    visible: Boolean,
    message: String = "Memproses...",
) {
    if (!visible) return
    val tokens = NerpThemeTokens.colors
    val focusRequester = remember { FocusRequester() }

    LaunchedEffect(visible) {
        runCatching { focusRequester.requestFocus() }
    }

    Box(
        Modifier
            .fillMaxSize()
            .testTag("nerp_loading_overlay")
            .background(tokens.overlayScrim)
            .focusRequester(focusRequester)
            .focusable()
            .onPreviewKeyEvent { true } // cegat seluruh shortcut keyboard selama proses kritis
            .clickable(indication = null, interactionSource = remember { MutableInteractionSource() }) {},
        contentAlignment = Alignment.Center,
    ) {
        Surface(
            shape = NerpShapes.card,
            color = tokens.overlayCardBg,
            shadowElevation = 8.dp,
        ) {
            Row(
                Modifier.padding(horizontal = 24.dp, vertical = 18.dp),
                verticalAlignment = Alignment.CenterVertically,
                horizontalArrangement = Arrangement.spacedBy(14.dp),
            ) {
                NerpSpinner(size = 28.dp)
                Text(
                    text = message,
                    style = MaterialTheme.typography.bodyMedium,
                    color = MaterialTheme.colorScheme.onSurface,
                )
            }
        }
    }
}

/** Layar pembuka NERP dengan slot logo transparan. */
@Composable
fun NerpSplash(
    progress: Float?,
    status: String,
    version: String,
    logo: @Composable () -> Unit,
) {
    Box(
        Modifier
            .fillMaxSize()
            .background(Brush.verticalGradient(listOf(NerpPalette.Navy900, NerpPalette.Navy800, NerpPalette.Navy700))),
    ) {
        Column(
            Modifier.align(Alignment.Center).width(380.dp),
            horizontalAlignment = Alignment.CenterHorizontally,
        ) {
            logo()
            Spacer(Modifier.height(20.dp))
            Text("NERP", color = Color.White, fontSize = 40.sp, fontWeight = FontWeight.Bold, letterSpacing = 4.sp)
            Spacer(Modifier.height(4.dp))
            Text("Naga Enterprise Resource Planning", color = NerpPalette.Navy200, fontSize = 14.sp)
            Spacer(Modifier.height(36.dp))
            NerpProgressBar(progress, track = Color.White.copy(alpha = 0.15f), color = NerpPalette.Orange500)
            Spacer(Modifier.height(12.dp))
            Text(status, color = NerpPalette.Navy200, fontSize = 12.sp)
        }
        Text(
            "Versi $version",
            Modifier.align(Alignment.BottomCenter).padding(24.dp),
            color = NerpPalette.Navy200.copy(alpha = 0.7f),
            fontSize = 11.sp,
        )
    }
}
