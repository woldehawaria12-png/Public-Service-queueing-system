using Amazon.S3;
using Amazon.S3.Model;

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
    private IAmazonS3? _s3;

    public UploadStorage(IWebHostEnvironment? env, IConfiguration? config)
    {
        _uploadsDir = Path.Combine(env?.ContentRootPath ?? Directory.GetCurrentDirectory(), "uploads");
        Directory.CreateDirectory(_uploadsDir);
        _bucket = config?["S3_BUCKET"] ?? Environment.GetEnvironmentVariable("S3_BUCKET");
        _endpoint = config?["S3_ENDPOINT"] ?? Environment.GetEnvironmentVariable("S3_ENDPOINT");
        _publicUrl = (config?["S3_PUBLIC_URL"] ?? Environment.GetEnvironmentVariable("S3_PUBLIC_URL"))?.TrimEnd('/');
        _region = config?["S3_REGION"] ?? Environment.GetEnvironmentVariable("S3_REGION") ?? "auto";
        _accessKey = config?["S3_ACCESS_KEY_ID"] ?? Environment.GetEnvironmentVariable("S3_ACCESS_KEY_ID");
        _secretKey = config?["S3_SECRET_ACCESS_KEY"] ?? Environment.GetEnvironmentVariable("S3_SECRET_ACCESS_KEY");
    }

    public bool IsS3Configured => !string.IsNullOrEmpty(_bucket) && !string.IsNullOrEmpty(_accessKey) && !string.IsNullOrEmpty(_secretKey);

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
            var path = Path.Combine(_uploadsDir, filename);
            await using var fs = File.Create(path);
            await file.CopyToAsync(fs, ct);
        }
        return filename;
    }

    public virtual string PublicUrl(string filename)
    {
        if (IsS3Configured)
        {
            if (!string.IsNullOrEmpty(_publicUrl)) return $"{_publicUrl}/{filename}";
            if (!string.IsNullOrEmpty(_endpoint)) return $"{_endpoint.TrimEnd('/')}/{_bucket}/{filename}";
            return $"https://{_bucket}.s3.{_region}.amazonaws.com/{filename}";
        }
        return $"/uploads/{filename}";
    }
}

public class BadRequestException : Exception
{
    public BadRequestException(string message) : base(message) { }
}
