# Keep Kotlinx Serialization DTOs & Room entities
-keepattributes *Annotation*, InnerClasses
-dontnote kotlinx.serialization.AnnotationsKt
-keepclassmembers class kotlinx.serialization.json.** {
    *** Companion;
}
-keepclasseswithmembers class kotlinx.serialization.json.** {
    kotlinx.serialization.KSerializer serializer(...);
}
-keep,includedescriptorclasses class id.nerp.sfa.data.remote.**$$serializer { *; }
-keepclassmembers class id.nerp.sfa.data.remote.** {
    *** Companion;
}
-keep,includedescriptorclasses class id.nerp.sfa.domain.**$$serializer { *; }
-keepclassmembers class id.nerp.sfa.domain.** {
    *** Companion;
}
