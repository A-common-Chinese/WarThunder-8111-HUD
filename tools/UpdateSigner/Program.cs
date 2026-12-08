// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Security.Cryptography;

if (args.Length < 1)
{
    Console.Error.WriteLine("usage: UpdateSigner generate <private.pem> <public.pem>");
    Console.Error.WriteLine("       UpdateSigner sign <manifest> <private.pem> <signature.sig>");
    Console.Error.WriteLine("       UpdateSigner verify <manifest> <signature.sig> <public.pem>");
    return 2;
}

try
{
    switch (args[0].ToLowerInvariant())
    {
        case "generate":
            if (args.Length != 3) return Usage();
            using (var ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256))
            {
                File.WriteAllText(args[1], ecdsa.ExportPkcs8PrivateKeyPem());
                File.WriteAllText(args[2], ecdsa.ExportSubjectPublicKeyInfoPem());
            }
            Console.WriteLine("generated P-256 keypair");
            return 0;
        case "sign":
            if (args.Length != 4) return Usage();
            using (var ecdsa = ECDsa.Create())
            {
                ecdsa.ImportFromPem(File.ReadAllText(args[2]));
                var signature = ecdsa.SignData(File.ReadAllBytes(args[1]), HashAlgorithmName.SHA256,
                    DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
                File.WriteAllBytes(args[3], signature);
            }
            Console.WriteLine("signed " + args[1]);
            return 0;
        case "verify":
            if (args.Length != 4) return Usage();
            using (var ecdsa = ECDsa.Create())
            {
                ecdsa.ImportFromPem(File.ReadAllText(args[3]));
                var ok = ecdsa.VerifyData(File.ReadAllBytes(args[1]), File.ReadAllBytes(args[2]),
                    HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
                Console.WriteLine(ok ? "signature OK" : "signature INVALID");
                return ok ? 0 : 1;
            }
        default:
            return Usage();
    }
}
catch (Exception ex)
{
    Console.Error.WriteLine(ex.Message);
    return 1;
}

static int Usage()
{
    Console.Error.WriteLine("usage: UpdateSigner generate|sign|verify ...");
    return 2;
}
