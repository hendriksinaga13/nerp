package id.nerp.sfa.data.remote

import kotlinx.serialization.json.Json
import okhttp3.Interceptor
import okhttp3.MediaType.Companion.toMediaType
import okhttp3.OkHttpClient
import retrofit2.Response
import retrofit2.Retrofit
import retrofit2.converter.kotlinx.serialization.asConverterFactory
import retrofit2.http.Body
import retrofit2.http.GET
import retrofit2.http.POST
import retrofit2.http.Path
import java.util.UUID
import java.util.concurrent.TimeUnit

interface NerpSfaApiService {
    @POST("api/v1/auth/login")
    suspend fun login(@Body request: LoginRequest): Response<AuthTokenResponse>

    @POST("api/v1/auth/refresh")
    suspend fun refreshToken(@Body request: RefreshTokenRequest): Response<AuthTokenResponse>

    @GET("api/v1/sfa/policy")
    suspend fun getSyncPolicy(): Response<OfflineSyncPolicyDto>

    @POST("api/v1/sfa/sync/batch")
    suspend fun submitSyncBatch(@Body request: SubmitSyncBatchRequest): Response<SyncBatchResponseDto>

    @GET("api/v1/sfa/health/{deviceId}")
    suspend fun getDeviceHealth(@Path("deviceId") deviceId: String): Response<DeviceSyncHealthDto>

    @GET("api/v1/masterdata/customers")
    suspend fun listCustomers(): Response<List<CustomerDto>>

    @GET("api/v1/masterdata/products")
    suspend fun listProducts(): Response<List<ProductDto>>

    @GET("api/v1/masterdata/price-lists")
    suspend fun listPriceLists(): Response<List<PriceListDto>>
}

object NerpApiClientFactory {
    val json: Json = Json {
        ignoreUnknownKeys = true
        isLenient = true
        encodeDefaults = true
    }

    fun create(baseUrl: String, accessTokenProvider: () -> String?): NerpSfaApiService {
        val normalized = baseUrl.trim().trimEnd('/') + "/"
        val authAndCorrelationInterceptor = Interceptor { chain ->
            val original = chain.request()
            val builder = original.newBuilder()
                .header("X-Correlation-Id", UUID.randomUUID().toString())
                .header("Accept", "application/json")
            val token = accessTokenProvider()
            if (!token.isNullOrBlank()) {
                builder.header("Authorization", "Bearer $token")
            }
            chain.proceed(builder.build())
        }

        val okHttp = OkHttpClient.Builder()
            .connectTimeout(15, TimeUnit.SECONDS)
            .readTimeout(30, TimeUnit.SECONDS)
            .writeTimeout(30, TimeUnit.SECONDS)
            .addInterceptor(authAndCorrelationInterceptor)
            .build()

        return Retrofit.Builder()
            .baseUrl(normalized)
            .client(okHttp)
            .addConverterFactory(json.asConverterFactory("application/json".toMediaType()))
            .build()
            .create(NerpSfaApiService::class.java)
    }
}
