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
    public async Task<string> EnviarAsync(string? etagAnterior)
    {
        var pedido = new PutObjectRequest
        {
            BucketName = Bucket,
            Key = Chave,
            InputStream = new MemoryStream(Cifra.Cifrar(File.ReadAllBytes(Copias.FazerCopia("sync")), _password)),
            DisablePayloadSigning = true,
            DisableDefaultChecksumValidation = true
        };

        if (etagAnterior is null) pedido.IfNoneMatch = "*";
        else pedido.IfMatch = etagAnterior;

        var resposta = await _s3.PutObjectAsync(pedido);
        return resposta.ETag;
    }
}