package id.nerp.sfa.ui

import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.darkColorScheme
import androidx.compose.material3.lightColorScheme
import androidx.compose.runtime.Composable
import androidx.compose.ui.graphics.Color

private val NerpLightColors = lightColorScheme(
    primary = Color(0xFF0F4C81),
    onPrimary = Color.White,
    primaryContainer = Color(0xFFD6E6F7),
    onPrimaryContainer = Color(0xFF072642),
    secondary = Color(0xFF0D7A5F),
    onSecondary = Color.White,
    error = Color(0xFFB3261E),
    onError = Color.White,
    background = Color(0xFFF6F8FA),
    onBackground = Color(0xFF101828),
    surface = Color.White,
    onSurface = Color(0xFF101828)
)

private val NerpDarkColors = darkColorScheme(
    primary = Color(0xFF8CC2F8),
    onPrimary = Color(0xFF062540),
    secondary = Color(0xFF6FE3C3),
    onSecondary = Color(0xFF043225),
    background = Color(0xFF0E141B),
    onBackground = Color(0xFFF2F4F7),
    surface = Color(0xFF161F2A),
    onSurface = Color(0xFFF2F4F7)
)

@Composable
fun NerpSfaTheme(
    darkTheme: Boolean = false,
    content: @Composable () -> Unit
) {
    MaterialTheme(
        colorScheme = if (darkTheme) NerpDarkColors else NerpLightColors,
        content = content
    )
}
