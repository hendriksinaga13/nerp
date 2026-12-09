package id.nerp.ui.components

import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.ExperimentalFoundationApi
import androidx.compose.foundation.TooltipArea
import androidx.compose.foundation.TooltipPlacement
import androidx.compose.foundation.border
import androidx.compose.foundation.interaction.MutableInteractionSource
import androidx.compose.foundation.interaction.collectIsFocusedAsState
import androidx.compose.foundation.interaction.collectIsHoveredAsState
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.material3.Button
import androidx.compose.material3.ButtonDefaults
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.remember
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.painter.Painter
import androidx.compose.ui.input.pointer.PointerIcon
import androidx.compose.ui.input.pointer.pointerHoverIcon
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.semantics.stateDescription
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.DpOffset
import androidx.compose.ui.unit.dp
import id.nerp.ui.theme.NerpShapes
import id.nerp.ui.theme.NerpThemeTokens

/**
 * Pakai satu tombol Primary per layar untuk aksi utama (Simpan, Posting).
 * Accent hanya untuk aksi yang menghasilkan dokumen/uang (Buat faktur).
 */
enum class ButtonKind { Primary, Accent, Secondary, Ghost, Danger }

enum class ButtonSize(val height: Dp, val horizontal: Dp, val icon: Dp) {
    Small(30.dp, 12.dp, 16.dp),
    Medium(36.dp, 16.dp, 18.dp),
    Large(44.dp, 22.dp, 20.dp),
}

@Composable
fun NerpButton(
    text: String,
    onClick: () -> Unit,
    modifier: Modifier = Modifier,
    kind: ButtonKind = ButtonKind.Primary,
    size: ButtonSize = ButtonSize.Medium,
    icon: Painter? = null,
    loading: Boolean = false,
    enabled: Boolean = true,
) {
    val tokens = NerpThemeTokens.colors
    val interaction = remember { MutableInteractionSource() }
    val focused by interaction.collectIsFocusedAsState()
    val hovered by interaction.collectIsHoveredAsState()

    val baseContainer: Color
    val hoverContainer: Color
    val content: Color
    when (kind) {
        ButtonKind.Primary -> {
            baseContainer = tokens.primaryAction
            hoverContainer = tokens.primaryActionHover
            content = tokens.onPrimaryAction
        }
        ButtonKind.Accent -> {
            baseContainer = tokens.accent
            hoverContainer = tokens.accentHover
            content = tokens.onAccent
        }
        ButtonKind.Secondary -> {
            baseContainer = tokens.secondaryBg
            hoverContainer = tokens.secondaryHoverBg
            content = tokens.secondaryContent
        }
        ButtonKind.Ghost -> {
            baseContainer = Color.Transparent
            hoverContainer = tokens.ghostHoverBg
            content = tokens.ghostContent
        }
        ButtonKind.Danger -> {
            baseContainer = tokens.danger
            hoverContainer = tokens.dangerHover
            content = tokens.onDanger
        }
    }

    val container = if (enabled && !loading && hovered) hoverContainer else baseContainer
    val border = if (kind == ButtonKind.Secondary && !focused) {
        BorderStroke(1.dp, if (enabled) tokens.secondaryBorder else tokens.border)
    } else {
        null
    }

    Button(
        onClick = { if (!loading) onClick() },
        enabled = enabled,
        modifier = modifier
            .height(size.height)
            .pointerHoverIcon(if (enabled && !loading) PointerIcon.Hand else PointerIcon.Default)
            .then(if (focused) Modifier.border(2.dp, tokens.focusRing, NerpShapes.control) else Modifier)
            .semantics {
                if (loading) stateDescription = "Memproses"
            },
        shape = NerpShapes.control,
        colors = ButtonDefaults.buttonColors(
            containerColor = container,
            contentColor = content,
            disabledContainerColor = if (kind == ButtonKind.Ghost) Color.Transparent else tokens.disabledBg,
            disabledContentColor = tokens.disabledContent,
        ),
        border = border,
        elevation = null,
        contentPadding = PaddingValues(horizontal = size.horizontal),
        interactionSource = interaction,
    ) {
        if (loading) {
            NerpSpinner(size = size.icon, color = content, strokeWidth = 2.dp)
            Spacer(Modifier.width(8.dp))
        } else if (icon != null) {
            Icon(icon, contentDescription = null, modifier = Modifier.size(size.icon))
            Spacer(Modifier.width(8.dp))
        }
        Text(text, style = MaterialTheme.typography.labelLarge)
    }
}

/**
 * Tombol ikon untuk baris tabel dan toolbar desktop, adaptif Light/Dark Mode
 * dengan TooltipArea & hint shortcut keyboard.
 */
@OptIn(ExperimentalFoundationApi::class)
@Composable
fun NerpIconButton(
    icon: Painter,
    description: String,
    onClick: () -> Unit,
    modifier: Modifier = Modifier,
    tint: Color = NerpThemeTokens.colors.iconMuted,
    enabled: Boolean = true,
    shortcut: String? = null,
) {
    val tokens = NerpThemeTokens.colors
    val tooltipText = if (shortcut != null) "$description ($shortcut)" else description

    TooltipArea(
        tooltip = {
            Surface(
                shape = NerpShapes.control,
                color = MaterialTheme.colorScheme.inverseSurface,
                shadowElevation = 4.dp,
            ) {
                Text(
                    text = tooltipText,
                    style = MaterialTheme.typography.bodySmall,
                    color = MaterialTheme.colorScheme.inverseOnSurface,
                    modifier = Modifier.padding(horizontal = 10.dp, vertical = 6.dp),
                )
            }
        },
        delayMillis = 450,
        tooltipPlacement = TooltipPlacement.CursorPoint(
            alignment = Alignment.BottomEnd,
            offset = DpOffset(0.dp, 8.dp),
        ),
    ) {
        IconButton(
            onClick = onClick,
            enabled = enabled,
            modifier = modifier
                .size(32.dp)
                .pointerHoverIcon(if (enabled) PointerIcon.Hand else PointerIcon.Default),
        ) {
            Icon(
                painter = icon,
                contentDescription = description,
                modifier = Modifier.size(18.dp),
                tint = if (enabled) tint else tokens.disabledContent,
            )
        }
    }
}
