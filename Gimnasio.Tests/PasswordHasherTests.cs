using Gimnasio.Auth;

namespace Gimnasio.Tests;

public class PasswordHasherTests
{
    [Fact]
    public void Hash_y_Verificar_hacen_roundtrip()
    {
        var hash = PasswordHasher.Hash("clave-secreta-123");

        Assert.True(PasswordHasher.Verificar("clave-secreta-123", hash));
    }

    [Fact]
    public void Verificar_falla_con_password_incorrecta()
    {
        var hash = PasswordHasher.Hash("clave-secreta-123");

        Assert.False(PasswordHasher.Verificar("otra-clave", hash));
    }

    [Fact]
    public void Hash_produce_salt_distinto_en_cada_llamada()
    {
        var a = PasswordHasher.Hash("misma-clave");
        var b = PasswordHasher.Hash("misma-clave");

        Assert.NotEqual(a, b);
        Assert.True(PasswordHasher.Verificar("misma-clave", a));
        Assert.True(PasswordHasher.Verificar("misma-clave", b));
    }

    [Theory]
    [InlineData("")]
    [InlineData("no-tiene-puntos")]
    [InlineData("solo.dos")]
    public void Verificar_devuelve_false_con_hash_malformado(string hash)
    {
        Assert.False(PasswordHasher.Verificar("x", hash));
    }
}
