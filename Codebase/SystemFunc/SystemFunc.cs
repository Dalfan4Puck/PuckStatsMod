using System;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEngine;

namespace Codebase {
    public static class SystemFunc {
        public static T GetPrivateField<T>(Type typeContainingField, object instanceOfType, string fieldName) {
            // Include Public so fields that were promoted from private to public across game
            // updates (e.g. Goal.Team in b1153) are still resolved instead of throwing an NRE.
            FieldInfo field = typeContainingField.GetField(fieldName, BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance);
            if (field == null)
                throw new MissingFieldException(typeContainingField.FullName, fieldName);

            return (T)field.GetValue(instanceOfType);
        }

        /// <summary>
        /// Function that returns a Stick instance from a GameObject.
        /// </summary>
        /// <param name="gameObject">GameObject, GameObject to use.</param>
        /// <returns>Stick, found Stick object or null.</returns>
        public static Stick GetStick(GameObject gameObject) {
            return gameObject.GetComponent<Stick>();
        }

        /// <summary>
        /// Function that returns a PlayerBody instance from a GameObject.
        /// </summary>
        /// <param name="gameObject">GameObject, GameObject to use.</param>
        /// <returns>PlayerBody, found PlayerBody object or null.</returns>
        public static PlayerBody GetPlayerBody(GameObject gameObject) {
            return gameObject.GetComponent<PlayerBody>();
        }

        /// <summary>
        /// Reads a bool PlayerBody field that may be a plain bool (pre-b1117) or NetworkVariable&lt;bool&gt; (b1117+).
        /// </summary>
        public static bool GetPlayerBodyBoolField(PlayerBody body, string fieldName) {
            if (body == null || string.IsNullOrEmpty(fieldName))
                return false;

            try {
                FieldInfo field = typeof(PlayerBody).GetField(fieldName, BindingFlags.Instance | BindingFlags.Public);
                if (field == null)
                    return false;

                object raw = field.GetValue(body);
                if (raw is bool direct)
                    return direct;

                PropertyInfo valueProp = raw?.GetType().GetProperty("Value", BindingFlags.Instance | BindingFlags.Public);
                if (valueProp != null && valueProp.PropertyType == typeof(bool))
                    return (bool)valueProp.GetValue(raw);
            }
            catch { }

            return false;
        }

        public static bool GetHasFallen(PlayerBody body) => body != null && body.HasFallen;

        public static bool GetHasSlipped(PlayerBody body) => body != null && body.HasSlipped;

        public static string RemoveWhitespace(string input) {
            return new string(input
                .Where(c => !Char.IsWhiteSpace(c))
                .ToArray());
        }

        public class StreamString {
            private readonly Stream _ioStream;
            private readonly UnicodeEncoding _streamEncoding;

            public bool IsConnected {
                get {
                    if (_ioStream is NamedPipeClientStream clientIOStream)
                        return clientIOStream.IsConnected;
                    if (_ioStream is NamedPipeServerStream serverIOStream)
                        return serverIOStream.IsConnected;

                    return false;
                }
            }

            public StreamString(Stream ioStream) {
                _ioStream = ioStream;
                _streamEncoding = new UnicodeEncoding();
            }

            public string ReadString() {
                int len = _ioStream.ReadByte() * 256;
                len += _ioStream.ReadByte();
                byte[] inBuffer = new byte[len];
                _ioStream.Read(inBuffer, 0, len);

                return _streamEncoding.GetString(inBuffer);
            }

            public int WriteString(string outString) {
                byte[] outBuffer = _streamEncoding.GetBytes(outString);
                int len = outBuffer.Length;
                if (len > UInt16.MaxValue)
                    len = (int)UInt16.MaxValue;

                _ioStream.WriteByte((byte)(len / 256));
                _ioStream.WriteByte((byte)(len & 255));
                _ioStream.Write(outBuffer, 0, len);
                _ioStream.Flush();

                return outBuffer.Length + 2;
            }

            public void Close() {
                _ioStream.Close();
            }
        }
    }
}
