/*
 * GloebitCallbackSignature.cs is part of OpenSim-MoneyModule-Gloebit
 * Copyright (C) 2026 Gloebit LLC
 *
 * OpenSim-MoneyModule-Gloebit is free software: you can redistribute it and/or modify
 * it under the terms of the GNU Lesser General Public License as published by
 * the Free Software Foundation, either version 3 of the License, or
 * (at your option) any later version.
 *
 * OpenSim-MoneyModule-Gloebit is distributed in the hope that it will be useful,
 * but WITHOUT ANY WARRANTY; without even the implied warranty of
 * MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
 * GNU Lesser General Public License for more details.
 *
 * You should have received a copy of the GNU Lesser General Public License
 * along with OpenSim-MoneyModule-Gloebit.  If not, see <https://www.gnu.org/licenses/>.
 */

using System;
using System.Security.Cryptography;
using System.Text;

namespace Gloebit.GloebitMoneyModule
{
    /// <summary>
    /// Signs the enact/consume/cancel callback urls this module gives Gloebit, so the
    /// /gloebit/transaction handler only acts on urls this module built, and signs the startup
    /// report this module sends Gloebit (ComputeModuleReport), so Gloebit knows it came from this app.
    /// The signature is an HMAC-SHA256 of the transaction id and requested state, keyed with the app's secret,
    /// which only this module and Gloebit know.  Gloebit calls the urls exactly as given, so it needs no change.
    /// </summary>
    public static class GloebitCallbackSignature
    {
        /// <summary>Name of the query argument carrying the signature.</summary>
        public const string QueryArg = "sig";

        /// <summary>
        /// Returns the hex signature for the callback requesting state for transactionID.
        /// </summary>
        public static string Compute(string secret, string transactionID, string state)
        {
            string message = String.Format("gloebit-hold-callback\n{0}\n{1}", transactionID.ToLowerInvariant(), state);
            using (HMACSHA256 hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret ?? String.Empty))) {
                return ToHex(hmac.ComputeHash(Encoding.UTF8.GetBytes(message)));
            }
        }

        /// <summary>
        /// ComputeModuleReport returns the hex signature for a startup report body: an HMAC-SHA256,
        /// keyed with the app's secret, of "gloebit-module-report\n" followed by body exactly as sent.
        /// Gloebit's /module-report endpoint computes the same to verify it.
        /// </summary>
        public static string ComputeModuleReport(string secret, string body)
        {
            string message = "gloebit-module-report\n" + body;
            using (HMACSHA256 hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret ?? String.Empty))) {
                return ToHex(hmac.ComputeHash(Encoding.UTF8.GetBytes(message)));
            }
        }

        /// <summary>
        /// Reports whether signature is the one this module would have put on the callback requesting state for transactionID.
        /// </summary>
        public static bool IsValid(string secret, string transactionID, string state, string signature)
        {
            if (String.IsNullOrEmpty(secret) || String.IsNullOrEmpty(transactionID) || String.IsNullOrEmpty(state) || String.IsNullOrEmpty(signature)) {
                return false;
            }
            byte[] expected = Encoding.ASCII.GetBytes(Compute(secret, transactionID, state));
            byte[] actual = Encoding.ASCII.GetBytes(signature.ToLowerInvariant());
            return FixedTimeEquals(expected, actual);
        }

        /// <summary>
        /// ToHex returns bytes as lowercase hex.  (Convert.ToHexString needs .NET 5, and this branch
        /// builds for the .NET Framework / Mono runtime OpenSim 0.9.2 uses.)
        /// </summary>
        public static string ToHex(byte[] bytes)
        {
            return BitConverter.ToString(bytes).Replace("-", "").ToLowerInvariant();
        }

        /// <summary>
        /// RandomHex returns n cryptographically random bytes as lowercase hex.
        /// </summary>
        public static string RandomHex(int n)
        {
            byte[] bytes = new byte[n];
            using (RNGCryptoServiceProvider rng = new RNGCryptoServiceProvider()) {
                rng.GetBytes(bytes);
            }
            return ToHex(bytes);
        }

        /// <summary>
        /// FixedTimeEquals reports whether a and b are equal, taking the same time wherever they differ,
        /// so a caller can't learn a valid signature one byte at a time.
        /// </summary>
        private static bool FixedTimeEquals(byte[] a, byte[] b)
        {
            if (a.Length != b.Length) {
                return false;
            }
            int diff = 0;
            for (int i = 0; i < a.Length; i++) {
                diff |= a[i] ^ b[i];
            }
            return diff == 0;
        }
    }
}
