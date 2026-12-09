package id.nerp.ui.theme

import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.ColorScheme
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Shapes
import androidx.compose.material3.Typography
import androidx.compose.material3.darkColorScheme
import androidx.compose.material3.lightColorScheme
import androidx.compose.runtime.Composable
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.Immutable
import androidx.compose.runtime.ReadOnlyComposable
import androidx.compose.runtime.staticCompositionLocalOf
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.text.TextStyle
import androidx.compose.ui.text.font.FontFamily
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import id.nerp.desktop.resources.Res
import id.nerp.desktop.resources.inter_bold
import id.nerp.desktop.resources.inter_medium
import id.nerp.desktop.resources.inter_regular
import id.nerp.desktop.resources.inter_semibold
import org.jetbrains.compose.resources.Font

/**
 * Palet NERP terpusat (ADR-002).
 * Deep Navy untuk struktur & aksi utama, Oranye terbatas untuk aksi bernilai/progress/fokus,
 * dan Hijau untuk status positif/sukses. Ubah identitas warna hanya di sini.
 */
object NerpPalette {
    // Navy: warna utama
    val Navy900 = Color(0xFF0A1F44)
    val Navy800 = Color(0xFF0F2C5E)
    val Navy700 = Color(0xFF14397A)
    val Navy600 = Color(0xFF1D4C9C)
    val NavyLight = Color(0xFF8FB3EA)
    val Navy200 = Color(0xFFC9D8F0)
    val Navy100 = Color(0xFFE2EBF8)
    val Navy50 = Color(0xFFF2F6FC)

    // Oranye: aksen terbatas untuk aksi bernilai dokumen/uang, progress, dan fokus keyboard
    val Orange600 = Color(0xFFD96F0B)
    val Orange500 = Color(0xFFF58A1F)
    val OrangeHover = Color(0xFFE27A12)
    val Orange100 = Color(0xFFFDE8D0)

    // Netral (sedikit kebiruan agar serasi dengan navy)
    val Slate900 = Color(0xFF16202F)
    val Slate700 = Color(0xFF3A4659)
    val Slate600 = Color(0xFF515D70)
    val Slate500 = Color(0xFF6B7688)
    val Slate400 = Color(0xFF9AA4B4)
    val Slate300 = Color(0xFFC5CCD8)
    val Slate200 = Color(0xFFDDE2EA)
    val Slate100 = Color(0xFFEDF0F5)
    val Slate50 = Color(0xFFF6F8FB)
    val White = Color(0xFFFFFFFF)

    // Status (Light)
    val Success = Color(0xFF1E8E5A)
    val SuccessBg = Color(0xFFE1F5EA)
    val Warning = Color(0xFFB87A00)
    val WarningBg = Color(0xFFFFF1CC)
    val Danger = Color(0xFFC8383A)
    val DangerHover = Color(0xFFB02E30)
    val DangerBg = Color(0xFFFBE4E4)
    val Info = Color(0xFF1F6FD1)
    val InfoBg = Color(0xFFE0EDFC)

    // Status (Dark)
    val DarkSuccess = Color(0xFF4CD693)
    val DarkSuccessBg = Color(0xFF113525)
    val DarkWarning = Color(0xFFF3BA42)
    val DarkWarningBg = Color(0xFF3A2D10)
    val DarkDanger = Color(0xFFF08080)
    val DarkDangerBg = Color(0xFF3D1A1C)
    val DarkInfo = Color(0xFF7CB4FA)
    val DarkInfoBg = Color(0xFF132A4A)

    // Tema gelap
    val DarkBackground = Color(0xFF0B1424)
    val DarkSurface = Color(0xFF111D33)
    val DarkSurfaceVariant = Color(0xFF1A2842)
    val DarkHover = Color(0xFF213354)
    val DarkOutline = Color(0xFF3A4B69)
    val DarkOutlineSubtle = Color(0xFF26364F)
    val DarkOnSurface = Color(0xFFE6ECF5)
}

/**
 * Token warna semantik adaptif Light/Dark Mode agar seluruh komponen NERP
 * (tombol, tabel, badge, skeleton, overlay) konsisten pada kedua tema.
 */
@Immutable
data class NerpExtendedColors(
    val isDark: Boolean,
    val primaryAction: Color,
    val primaryActionHover: Color,
    val onPrimaryAction: Color,
    val accent: Color,
    val accentHover: Color,
    val onAccent: Color,
    val secondaryBg: Color,
    val secondaryHoverBg: Color,
    val secondaryContent: Color,
    val secondaryBorder: Color,
    val ghostHoverBg: Color,
    val ghostContent: Color,
    val danger: Color,
    val dangerHover: Color,
    val onDanger: Color,
    val disabledBg: Color,
    val disabledContent: Color,
    val focusRing: Color,
    val success: Color,
    val successBg: Color,
    val warning: Color,
    val warningBg: Color,
    val dangerBg: Color,
    val info: Color,
    val infoBg: Color,
    val tableHeaderBg: Color,
    val tableRowHover: Color,
    val skeletonBase: Color,
    val skeletonShimmer: Color,
    val progressTrack: Color,
    val overlayScrim: Color,
    val overlayCardBg: Color,
    val sidebarBg: Color,
    val sidebarActiveBg: Color,
    val sidebarText: Color,
    val sidebarMuted: Color,
    val border: Color,
    val borderStrong: Color,
    val iconMuted: Color,
)

private val LightExtendedColors = NerpExtendedColors(
    isDark = false,
    primaryAction = NerpPalette.Navy700,
    primaryActionHover = NerpPalette.Navy600,
    onPrimaryAction = NerpPalette.White,
    accent = NerpPalette.Orange500,
    accentHover = NerpPalette.OrangeHover,
    onAccent = NerpPalette.Navy900,
    secondaryBg = NerpPalette.White,
    secondaryHoverBg = NerpPalette.Navy50,
    secondaryContent = NerpPalette.Navy700,
    secondaryBorder = NerpPalette.Slate300,
    ghostHoverBg = NerpPalette.Navy50,
    ghostContent = NerpPalette.Navy700,
    danger = NerpPalette.Danger,
    dangerHover = NerpPalette.DangerHover,
    onDanger = NerpPalette.White,
    disabledBg = NerpPalette.Slate100,
    disabledContent = NerpPalette.Slate400,
    focusRing = NerpPalette.Orange500,
    success = NerpPalette.Success,
    successBg = NerpPalette.SuccessBg,
    warning = NerpPalette.Warning,
    warningBg = NerpPalette.WarningBg,
    dangerBg = NerpPalette.DangerBg,
    info = NerpPalette.Info,
    infoBg = NerpPalette.InfoBg,
    tableHeaderBg = NerpPalette.Slate50,
    tableRowHover = NerpPalette.Navy50,
    skeletonBase = NerpPalette.Slate100,
    skeletonShimmer = NerpPalette.White.copy(alpha = 0.75f),
    progressTrack = NerpPalette.Navy100,
    overlayScrim = NerpPalette.Navy900.copy(alpha = 0.38f),
    overlayCardBg = NerpPalette.White,
    sidebarBg = NerpPalette.Navy900,
    sidebarActiveBg = NerpPalette.Navy700,
    sidebarText = NerpPalette.White,
    sidebarMuted = NerpPalette.Navy200,
    border = NerpPalette.Slate200,
    borderStrong = NerpPalette.Slate300,
    iconMuted = NerpPalette.Slate600,
)

private val DarkExtendedColors = NerpExtendedColors(
    isDark = true,
    primaryAction = NerpPalette.Navy600,
    primaryActionHover = NerpPalette.Navy700,
    onPrimaryAction = NerpPalette.White,
    accent = NerpPalette.Orange500,
    accentHover = NerpPalette.OrangeHover,
    onAccent = NerpPalette.Navy900,
    secondaryBg = NerpPalette.DarkSurfaceVariant,
    secondaryHoverBg = NerpPalette.DarkHover,
    secondaryContent = NerpPalette.DarkOnSurface,
    secondaryBorder = NerpPalette.DarkOutline,
    ghostHoverBg = NerpPalette.DarkSurfaceVariant,
    ghostContent = NerpPalette.NavyLight,
    danger = NerpPalette.Danger,
    dangerHover = NerpPalette.DangerHover,
    onDanger = NerpPalette.White,
    disabledBg = NerpPalette.DarkSurfaceVariant,
    disabledContent = NerpPalette.Slate500,
    focusRing = NerpPalette.Orange500,
    success = NerpPalette.DarkSuccess,
    successBg = NerpPalette.DarkSuccessBg,
    warning = NerpPalette.DarkWarning,
    warningBg = NerpPalette.DarkWarningBg,
    dangerBg = NerpPalette.DarkDangerBg,
    info = NerpPalette.DarkInfo,
    infoBg = NerpPalette.DarkInfoBg,
    tableHeaderBg = NerpPalette.DarkSurfaceVariant,
    tableRowHover = NerpPalette.DarkHover,
    skeletonBase = NerpPalette.DarkSurfaceVariant,
    skeletonShimmer = NerpPalette.DarkOutline.copy(alpha = 0.45f),
    progressTrack = NerpPalette.DarkSurfaceVariant,
    overlayScrim = Color.Black.copy(alpha = 0.55f),
    overlayCardBg = NerpPalette.DarkSurface,
    sidebarBg = Color(0xFF07152E),
    sidebarActiveBg = NerpPalette.Navy800,
    sidebarText = NerpPalette.DarkOnSurface,
    sidebarMuted = NerpPalette.Navy200.copy(alpha = 0.75f),
    border = NerpPalette.DarkOutlineSubtle,
    borderStrong = NerpPalette.DarkOutline,
    iconMuted = NerpPalette.Slate400,
)

val LocalNerpColors = staticCompositionLocalOf { LightExtendedColors }

private val LightColors: ColorScheme = lightColorScheme(
    primary = NerpPalette.Navy700,
    onPrimary = NerpPalette.White,
    primaryContainer = NerpPalette.Navy100,
    onPrimaryContainer = NerpPalette.Navy900,
    secondary = NerpPalette.Orange500,
    onSecondary = NerpPalette.Navy900,
    secondaryContainer = NerpPalette.Orange100,
    onSecondaryContainer = NerpPalette.Navy900,
    background = NerpPalette.Slate50,
    onBackground = NerpPalette.Slate900,
    surface = NerpPalette.White,
    onSurface = NerpPalette.Slate900,
    surfaceVariant = NerpPalette.Slate100,
    onSurfaceVariant = NerpPalette.Slate600,
    outline = NerpPalette.Slate300,
    outlineVariant = NerpPalette.Slate200,
    error = NerpPalette.Danger,
    onError = NerpPalette.White,
    errorContainer = NerpPalette.DangerBg,
    onErrorContainer = NerpPalette.Danger,
)

private val DarkColors: ColorScheme = darkColorScheme(
    primary = NerpPalette.NavyLight,
    onPrimary = NerpPalette.Navy900,
    primaryContainer = NerpPalette.Navy800,
    onPrimaryContainer = NerpPalette.Navy100,
    secondary = NerpPalette.Orange500,
    onSecondary = NerpPalette.Navy900,
    secondaryContainer = Color(0xFF422709),
    onSecondaryContainer = NerpPalette.Orange100,
    background = NerpPalette.DarkBackground,
    onBackground = NerpPalette.DarkOnSurface,
    surface = NerpPalette.DarkSurface,
    onSurface = NerpPalette.DarkOnSurface,
    surfaceVariant = NerpPalette.DarkSurfaceVariant,
    onSurfaceVariant = NerpPalette.Slate400,
    outline = NerpPalette.DarkOutline,
    outlineVariant = NerpPalette.DarkOutlineSubtle,
    error = NerpPalette.DarkDanger,
    onError = NerpPalette.Navy900,
    errorContainer = NerpPalette.DarkDangerBg,
    onErrorContainer = NerpPalette.DarkDanger,
)

object NerpShapes {
    val control = RoundedCornerShape(8.dp)
    val card = RoundedCornerShape(12.dp)
    val dialog = RoundedCornerShape(16.dp)
    val pill = RoundedCornerShape(percent = 50)
}

object NerpSpace {
    val xs = 4.dp
    val sm = 8.dp
    val md = 12.dp
    val lg = 16.dp
    val xl = 24.dp
    val xxl = 32.dp
}

@Composable
fun nerpFontFamily(): FontFamily = FontFamily(
    Font(Res.font.inter_regular, FontWeight.Normal),
    Font(Res.font.inter_medium, FontWeight.Medium),
    Font(Res.font.inter_semibold, FontWeight.SemiBold),
    Font(Res.font.inter_bold, FontWeight.Bold),
)

@Composable
private fun nerpTypography(fontFamily: FontFamily): Typography = Typography(
    headlineSmall = TextStyle(fontFamily = fontFamily, fontWeight = FontWeight.SemiBold, fontSize = 24.sp, lineHeight = 30.sp),
    titleLarge = TextStyle(fontFamily = fontFamily, fontWeight = FontWeight.SemiBold, fontSize = 20.sp, lineHeight = 26.sp),
    titleMedium = TextStyle(fontFamily = fontFamily, fontWeight = FontWeight.SemiBold, fontSize = 16.sp, lineHeight = 22.sp),
    bodyLarge = TextStyle(fontFamily = fontFamily, fontSize = 14.sp, lineHeight = 20.sp),
    bodyMedium = TextStyle(fontFamily = fontFamily, fontSize = 13.sp, lineHeight = 18.sp),
    bodySmall = TextStyle(fontFamily = fontFamily, fontSize = 12.sp, lineHeight = 16.sp),
    labelLarge = TextStyle(fontFamily = fontFamily, fontWeight = FontWeight.SemiBold, fontSize = 13.sp, lineHeight = 16.sp),
    labelMedium = TextStyle(fontFamily = fontFamily, fontWeight = FontWeight.Medium, fontSize = 12.sp, lineHeight = 16.sp),
)

/** Untuk kolom angka (harga, stok, saldo): tabular numerals agar lurus rata kanan di tabel. */
val NerpNumberStyle: TextStyle
    @Composable
    get() = TextStyle(
        fontFamily = nerpFontFamily(),
        fontWeight = FontWeight.Medium,
        fontSize = 13.sp,
        fontFeatureSettings = "tnum",
    )

object NerpThemeTokens {
    val colors: NerpExtendedColors
        @Composable
        @ReadOnlyComposable
        get() = LocalNerpColors.current
}

@Composable
fun NerpTheme(
    darkTheme: Boolean = false,
    content: @Composable () -> Unit,
) {
    val extended = if (darkTheme) DarkExtendedColors else LightExtendedColors
    val fontFamily = nerpFontFamily()

    CompositionLocalProvider(LocalNerpColors provides extended) {
        MaterialTheme(
            colorScheme = if (darkTheme) DarkColors else LightColors,
            typography = nerpTypography(fontFamily),
            shapes = Shapes(
                small = NerpShapes.control,
                medium = NerpShapes.card,
                large = NerpShapes.dialog,
            ),
            content = content,
        )
    }
}
