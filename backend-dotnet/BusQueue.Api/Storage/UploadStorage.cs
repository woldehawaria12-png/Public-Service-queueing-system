using Amazon.S3;
using Amazon.S3.Model;
using CloudinaryDotNet;
using CloudinaryDotNet.Actions;

namespace BusQueue.Api.Storage;

public class UploadStorage
{
    private readonly string _uploadsDir;
    private readonly string? _bucket;
    private readonly string? _endpoint;
    private readonly string? _publicUrl;
    private readonly string _region;
    private readonly string? _accessKey;
    private readonly string? _secretKey;
    private readonly string? _cloudName;
    private readonly string? _cloudApiKey;
    private readonly string? _cloudApiSecret;
    private readonly IServiceProvider? _services;
    private IAmazonS3? _s3;
    private Cloudinary? _cloudinary;

    public UploadStorage(IWebHostEnvironment? env, IConfiguration? config, IServiceProvider? services = null)
    {
        _services = services;
        _uploadsDir = Path.Combine(env?.ContentRootPath ?? Directory.GetCurrentDirectory(), "uploads");
        Directory.CreateDirectory(_uploadsDir);
        _bucket = config?["S3_BUCKET"] ?? Environment.GetEnvironmentVariable("S3_BUCKET");
        _endpoint = config?["S3_ENDPOINT"] ?? Environment.GetEnvironmentVariable("S3_ENDPOINT");
        _publicUrl = (config?["S3_PUBLIC_URL"] ?? Environment.GetEnvironmentVariable("S3_PUBLIC_URL"))?.TrimEnd('/');
        _region = config?["S3_REGION"] ?? Environment.GetEnvironmentVariable("S3_REGION") ?? "auto";
        _accessKey = config?["S3_ACCESS_KEY_ID"] ?? Environment.GetEnvironmentVariable("S3_ACCESS_KEY_ID");
        _secretKey = config?["S3_SECRET_ACCESS_KEY"] ?? Environment.GetEnvironmentVariable("S3_SECRET_ACCESS_KEY");
        _cloudName = config?["CLOUDINARY_CLOUD_NAME"] ?? Environment.GetEnvironmentVariable("CLOUDINARY_CLOUD_NAME");
        _cloudApiKey = config?["CLOUDINARY_API_KEY"] ?? Environment.GetEnvironmentVariable("CLOUDINARY_API_KEY");
        _cloudApiSecret = config?["CLOUDINARY_API_SECRET"] ?? Environment.GetEnvironmentVariable("CLOUDINARY_API_SECRET");
    }

    public bool IsCloudinaryConfigured => !string.IsNullOrEmpty(_cloudName) && !string.IsNullOrEmpty(_cloudApiKey) && !string.IsNullOrEmpty(_cloudApiSecret);
    public bool IsS3Configured => !string.IsNullOrEmpty(_bucket) && !string.IsNullOrEmpty(_accessKey) && !string.IsNullOrEmpty(_secretKey);

    private Cloudinary GetCloudinary()
    {
        if (_cloudinary is not null) return _cloudinary;
        var account = new Account(_cloudName, _cloudApiKey, _cloudApiSecret);
        _cloudinary = new Cloudinary(account);
        return _cloudinary;
    }

    private IAmazonS3 GetS3()
    {
        if (_s3 is not null) return _s3;
        var config = new AmazonS3Config { RegionEndpoint = Amazon.RegionEndpoint.GetBySystemName(_region == "auto" ? "us-east-1" : _region) };
        if (!string.IsNullOrEmpty(_endpoint))
        {
            config.ServiceURL = _endpoint;
            config.ForcePathStyle = true;
        }
        _s3 = new AmazonS3Client(_accessKey, _secretKey, config);
        return _s3;
    }

    public virtual async Task<string> SaveAsync(IFormFile file, string[] allowedExtensions, long maxBytes, CancellationToken ct = default)
    {
        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        var mime = file.ContentType ?? "";
        var allowed = allowedExtensions.Contains(ext, StringComparer.OrdinalIgnoreCase)
            && (allowedExtensions.Contains(".pdf", StringComparer.OrdinalIgnoreCase) ? mime.StartsWith("image/") || mime == "application/pdf" : mime.StartsWith("image/"));
        if (!allowed) throw new BadRequestException("File type not allowed.");
        if (file.Length > maxBytes) throw new BadRequestException("File too large.");

        var filename = $"{Guid.NewGuid():N}{ext}";
        if (IsCloudinaryConfigured)
        {
            await using var stream = file.OpenReadStream();
            using var ms = new MemoryStream();
            await stream.CopyToAsync(ms, ct);
            ms.Position = 0;
            var cloud = GetCloudinary();
            if (mime == "application/pdf")
            {
                var rawParams = new RawUploadParams
                {
                    File = new FileDescription(file.FileName, ms),
                    Folder = "busqueue",
                    UseFilename = false,
                    UniqueFilename = true
                };
                var rawResult = await cloud.UploadAsync(rawParams);
                if (rawResult.Error is not null) throw new BadRequestException($"Cloudinary upload failed: {rawResult.Error.Message}");
                return rawResult.SecureUrl?.ToString() ?? rawResult.Url?.ToString() ?? filename;
            }
            var uploadParams = new ImageUploadParams
            {
                File = new FileDescription(file.FileName, ms),
                Folder = "busqueue",
                UseFilename = false,
                UniqueFilename = true
            };
            var result = await cloud.UploadAsync(uploadParams);
            if (result.Error is not null) throw new BadRequestException($"Cloudinary upload failed: {result.Error.Message}");
            return result.SecureUrl?.ToString() ?? result.Url?.ToString() ?? filename;
        }
        if (IsS3Configured)
        {
            await using var stream = file.OpenReadStream();
            await GetS3().PutObjectAsync(new PutObjectRequest
            {
                BucketName = _bucket,
                Key = filename,
                InputStream = stream,
                ContentType = mime
            }, ct);
        }
        else
        {
            // No S3/Cloudinary: persist in Postgres so files survive redeploys.
            await using var ms = new MemoryStream();
            await file.CopyToAsync(ms, ct);
            if (_services is not null)
            {
                using var scope = _services.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<BusQueue.Api.Data.AppDbContext>();
                db.StoredFiles.Add(new BusQueue.Api.Data.StoredFile
                {
                    Id = filename,
                    ContentType = mime,
                    Data = ms.ToArray(),
                    CreatedAt = DateTime.UtcNow
                });
                await db.SaveChangesAsync(ct);
            }
            else
            {
                var path = Path.Combine(_uploadsDir, filename);
                await File.WriteAllBytesAsync(path, ms.ToArray(), ct);
            }
        }
        return filename;
    }

    public virtual string PublicUrl(string filename)
    {
        if (filename.StartsWith("http", StringComparison.OrdinalIgnoreCase)) return filename;
        if (IsCloudinaryConfigured) return filename;
        if (IsS3Configured)
        {
            if (!string.IsNullOrEmpty(_publicUrl)) return $"{_publicUrl}/{filename}";
            if (!string.IsNullOrEmpty(_endpoint)) return $"{_endpoint.TrimEnd('/')}/{_bucket}/{filename}";
            return $"https://{_bucket}.s3.{_region}.amazonaws.com/{filename}";
        }
        return $"/api/files/{filename}";
    }
}

public class BadRequestException : Exception
{
    public BadRequestException(string message) : base(message) { }
}
