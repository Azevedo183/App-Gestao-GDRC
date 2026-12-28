using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using System.IO;


namespace Gdrc.Desktop.Servicos;

public class SincronizacaoR2
{
    private const string Bucket = "gdrc";
    private const string Chave = "gdrc.db.enc";
    private readonly AmazonS3Client _s3;
    private readonly string _password;

    public SincronizacaoR2(string conta, string idChave, string segredo, string password)
    {
        _password = password;
        _s3 = new AmazonS3Client(
            new BasicAWSCredentials(idChave, segredo),
            new AmazonS3Config
            {
                // fica só com https://xxxx.r2.cloudflarestorage.com, mesmo que coles o nome do bucket no fim
                ServiceURL = new Uri(conta.Trim()).GetLeftPart(UriPartial.Authority),
                ForcePathStyle = true
            });
    }

    // etagAnterior = null significa "ainda não existe nada no R2"
    public async Task<string?> ObterEtagAsync(CancellationToken ct)
    {
        try { return (await _s3.GetObjectMetadataAsync(Bucket, Chave, ct)).ETag; }
        catch (AmazonS3Exception ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound) { return null; }
    }

    public async Task<string> EnviarAsync(byte[] dados, string? etag, CancellationToken ct)
    {
        var pedido = new PutObjectRequest
        {
            BucketName = Bucket,
            Key = Chave,
            InputStream = new MemoryStream(Cifra.Cifrar(dados, _password)),
            DisablePayloadSigning = true,
            DisableDefaultChecksumValidation = true
        };
        if (etag is null) pedido.IfNoneMatch = "*";
        else pedido.IfMatch = etag;

        return (await _s3.PutObjectAsync(pedido, ct)).ETag;
    }

    public async Task<(byte[] Dados, string Etag)> DescarregarAsync(CancellationToken ct)
    {
        using var r = await _s3.GetObjectAsync(Bucket, Chave, ct);
        using var memoria = new MemoryStream();
        await r.ResponseStream.CopyToAsync(memoria, ct);
        return (Cifra.Decifrar(memoria.ToArray(), _password), r.ETag);
    }
}