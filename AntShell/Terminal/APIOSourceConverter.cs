// *******************************************************************
//
//  Copyright (c) 2013-2014, Antmicro Ltd <antmicro.com>
//
// Permission is hereby granted, free of charge, to any person obtaining
// a copy of this software and associated documentation files (the
// "Software"), to deal in the Software without restriction, including
// without limitation the rights to use, copy, modify, merge, publish,
// distribute, sublicense, and/or sell copies of the Software, and to
// permit persons to whom the Software is furnished to do so, subject to
// the following conditions:
//
// The above copyright notice and this permission notice shall be
// included in all copies or substantial portions of the Software.
//
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND,
// EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF
// MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND
// NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE
// LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION
// OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION
// WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.
//
// *******************************************************************
using System;
using System.Collections.Concurrent;
using System.Threading;

namespace AntShell.Terminal
{
    public class APIOSourceConverter : IPassiveIOSource
    {
        public void Dispose()
        {
            if(activeSource is IDisposable disposable)
            {
                disposable.Dispose();
            }
        }

        #region IPassiveIOSource implementation

        // WARNING: this method is not intended to be used in parallel with `Read`
        // Returns true if `Read` is non-blocking (including EOF); false if `Read` would block
        public bool TryPeek(out int value)
        {
            value = EndOfFile;

            if(readCancelationTokenSource.IsCancellationRequested)
            {
                return true;
            }

            if(PeekedByteReady)
            {
                value = peekedByte;
                return true;
            }
            try
            {
                var returnImmediately = 0;
                if(buffer.TryTake(out value, returnImmediately, readCancelationTokenSource.Token))
                {
                    peekedByte = value;
                    if(value == EndOfFile)
                    {
                        readCancelationTokenSource.Cancel();
                    }
                    return true;
                }
            }
            catch(OperationCanceledException)
            {
                value = EndOfFile;
                return true;
            }

            return false;
        }

        // WARNING: this method is not intended to be used in parallel with `TryPeek`
        public int Read()
        {
            if(readCancelationTokenSource.IsCancellationRequested)
            {
                return EndOfFile;
            }

            int result;
            if(PeekedByteReady)
            {
                result = peekedByte;
                peekedByte = NoBytePeeked;
                return result;
            }

            try
            {
                result = buffer.Take(readCancelationTokenSource.Token);
            }
            catch(OperationCanceledException)
            {
                result = EndOfFile;
            }

            if(result == EndOfFile)
            {
                readCancelationTokenSource.Cancel();
            }

            return result;
        }

        private bool PeekedByteReady => peekedByte != NoBytePeeked;

        public void CancelRead()
        {
            readCancelationTokenSource.Cancel();
        }

        #endregion

        #region IIOSource implementation

        public void Flush()
        {
            activeSource.Flush();
        }

        public void Write(byte b)
        {
            activeSource.Write(b);
        }

        #endregion

        public APIOSourceConverter(IActiveIOSource source)
        {
            peekedByte = NoBytePeeked;
            readCancelationTokenSource = new CancellationTokenSource();
            activeSource = source;
            buffer = new BlockingCollection<int>();

            activeSource.ByteRead += buffer.Add;
        }

        public IActiveIOSource OriginalSource { get { return activeSource; } }

        private const int NoBytePeeked = -2;
        private const int EndOfFile = -1;

        private int peekedByte;
        private readonly CancellationTokenSource readCancelationTokenSource;

        private readonly IActiveIOSource activeSource;
        private readonly BlockingCollection<int> buffer;
    }
}

