using System;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;
using Mono.Security.Interface;

namespace BananaModManager.Loader.IL2Cpp
{
    internal static unsafe class CertificateValidation
    {
        private const uint X509_ASN_ENCODING = 0x00000001;
        private const uint AUTHTYPE_SERVER = 2;
        private static readonly IntPtr CERT_CHAIN_POLICY_SSL = new IntPtr(4);

        [StructLayout(LayoutKind.Sequential)]
        private struct CertEnhKeyUsage
        {
            public uint cUsageIdentifier;
            public IntPtr rgpszUsageIdentifier;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct CertUsageMatch
        {
            public uint dwType;
            public CertEnhKeyUsage Usage;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct CertChainPara
        {
            public int cbSize;
            public CertUsageMatch RequestedUsage;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct SSLExtraCertChainPolicyPara
        {
            public int cbSize;
            public uint dwAuthType;
            public uint fdwChecks;
            public char* pwszServerName;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct CertChainPolicyPara
        {
            public int cbSize;
            public uint dwFlags;
            public SSLExtraCertChainPolicyPara* pvExtraPolicyPara;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct CertChainPolicyStatus
        {
            public int cbSize;
            public uint dwError;
            public int lChainIndex;
            public int lElementIndex;
            public IntPtr pvExtraPolicyStatus;
        }

        [DllImport("crypt32.dll")]
        private static extern IntPtr CertCreateCertificateContext(uint dwCertEncodingType, byte[] pbCertEncoded, int cbCertEncoded);

        [DllImport("crypt32.dll")]
        private static extern bool CertFreeCertificateContext(IntPtr pCertContext);

        [DllImport("crypt32.dll")]
        private static extern bool CertGetCertificateChain(IntPtr hChainEngine, IntPtr pCertContext, IntPtr pTime, IntPtr hAdditionalStore, ref CertChainPara pChainPara, uint dwFlags, IntPtr pvReserved, out IntPtr ppChainContext);

        [DllImport("crypt32.dll")]
        private static extern void CertFreeCertificateChain(IntPtr pChainContext);

        [DllImport("crypt32.dll")]
        private static extern bool CertVerifyCertificateChainPolicy(IntPtr pszPolicyOID, IntPtr pChainContext, ref CertChainPolicyPara pPolicyPara, ref CertChainPolicyStatus pPolicyStatus);

        public static bool Validate(string targetHost, X509Certificate certificate, X509Chain chain, MonoSslPolicyErrors errors)
        {
            // Certificate chain
            var encoded = certificate.GetRawCertData();
            var context = CertCreateCertificateContext(X509_ASN_ENCODING, encoded, encoded.Length);
            var parameters = new CertChainPara
            {
                cbSize = sizeof(CertChainPara)
            };
            CertGetCertificateChain(IntPtr.Zero, context, IntPtr.Zero, IntPtr.Zero, ref parameters, 0, IntPtr.Zero, out var chainContext);

            // SSL policy
            bool isValid;
            fixed (char* serverName = targetHost)
            {
                var sslParameters = new SSLExtraCertChainPolicyPara
                {
                    cbSize = sizeof(SSLExtraCertChainPolicyPara),
                    dwAuthType = AUTHTYPE_SERVER,
                    pwszServerName = serverName
                };
                var policyParameters = new CertChainPolicyPara
                {
                    cbSize = sizeof(CertChainPolicyPara),
                    pvExtraPolicyPara = &sslParameters
                };
                var status = new CertChainPolicyStatus
                {
                    cbSize = sizeof(CertChainPolicyStatus)
                };
                isValid = CertVerifyCertificateChainPolicy(CERT_CHAIN_POLICY_SSL, chainContext, ref policyParameters, ref status) && status.dwError == 0;
            }

            // Cleanup
            CertFreeCertificateChain(chainContext);
            CertFreeCertificateContext(context);

            return isValid;
        }
    }
}
