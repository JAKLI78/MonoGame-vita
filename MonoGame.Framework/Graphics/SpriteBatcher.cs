// MonoGame - Copyright (C) The MonoGame Team
// This file is subject to the terms and conditions defined in
// file 'LICENSE.txt', which is part of this source code package.

using System;
using System.Collections.Generic;
#if VITA
using System.Runtime.InteropServices;
#endif

namespace Microsoft.Xna.Framework.Graphics
{
    /// <summary>
    /// This class handles the queueing of batch items into the GPU by creating the triangle tesselations
    /// that are used to draw the sprite textures. This class supports int.MaxValue number of sprites to be
    /// batched and will process them into short.MaxValue groups (strided by 6 for the number of vertices
    /// sent to the GPU). 
    /// </summary>
	internal unsafe class SpriteBatcher
	{
        /*
         * Note that this class is fundamental to high performance for SpriteBatch games. Please exercise
         * caution when making changes to this class.
         */

        /// <summary>
        /// Initialization size for the batch item list and queue.
        /// </summary>
        private const int InitialBatchSize = 256;
        /// <summary>
        /// The maximum number of batch items that can be processed per iteration
        /// </summary>
        private const int MaxBatchSize = short.MaxValue / 6; // 6 = 4 vertices unique and 2 shared, per quad
        /// <summary>
        /// Initialization size for the vertex array, in batch units.
        /// </summary>
		private const int InitialVertexArraySize = 256;

        /// <summary>
        /// The list of batch items to process.
        /// </summary>
	    private SpriteBatchItem[] _batchItemList;
        /// <summary>
        /// Index pointer to the next available SpriteBatchItem in _batchItemList.
        /// </summary>
        private int _batchItemCount;
        
        /// <summary>
        /// The target graphics device.
        /// </summary>
        private readonly GraphicsDevice _device;

        /// <summary>
        /// Vertex index array. The values in this array never change.
        /// </summary>
        private short[] _index;

        private VertexPositionColorTexture[] _vertexArray;

#if VITA
        // Every item's sort key and vertices, at the item's index (SpriteBatchItem._vitaKey, _vitaVertices),
        // and the sorted copy and order mgvita_sprite_sort makes of them
        private float* _vitaKeys;
        private VertexPositionColorTexture* _vitaVertices, _vitaSorted;
        private int* _vitaOrder;

        [DllImport("mgvita", EntryPoint = "mgvita_sprite_sort"), SuppressGCTransition]
        private static extern int VitaSpriteSort(float* keys, int count, VertexPositionColorTexture* vertices,
            VertexPositionColorTexture* sorted, int* order);

        // Grows the native buffers to the item list (contents kept) and points every item at its slots
        private void VitaAllocate()
        {
            int n = _batchItemList.Length;
            _vitaKeys = (float*)NativeMemory.Realloc(_vitaKeys, (nuint)(n * sizeof(float)));
            _vitaVertices = (VertexPositionColorTexture*)NativeMemory.Realloc(_vitaVertices, (nuint)(4 * n * sizeof(VertexPositionColorTexture)));
            _vitaSorted = (VertexPositionColorTexture*)NativeMemory.Realloc(_vitaSorted, (nuint)(4 * n * sizeof(VertexPositionColorTexture)));
            _vitaOrder = (int*)NativeMemory.Realloc(_vitaOrder, (nuint)(n * sizeof(int)));
            for (int i = 0; i < n; i++)
            {
                _batchItemList[i]._vitaKey = _vitaKeys + i;
                _batchItemList[i]._vitaVertices = _vitaVertices + 4 * i;
            }
        }
#endif

        public SpriteBatcher(GraphicsDevice device, int capacity = 0)
		{
            _device = device;

            if (capacity <= 0)
                capacity = InitialBatchSize;
            else
                capacity = (capacity + 63) & (~63); // ensure chunks of 64.

            _batchItemList = new SpriteBatchItem[capacity];
            _batchItemCount = 0;

            for (int i = 0; i < capacity; i++)
                _batchItemList[i] = new SpriteBatchItem();
#if VITA
            VitaAllocate();
#endif

            EnsureArrayCapacity(capacity);
		}

        /// <summary>
        /// Reuse a previously allocated SpriteBatchItem from the item pool. 
        /// if there is none available grow the pool and initialize new items.
        /// </summary>
        /// <returns></returns>
        public SpriteBatchItem CreateBatchItem()
        {
            if (_batchItemCount >= _batchItemList.Length)
            {
                var oldSize = _batchItemList.Length;
                var newSize = oldSize + oldSize/2; // grow by x1.5
                newSize = (newSize + 63) & (~63); // grow in chunks of 64.
                Array.Resize(ref _batchItemList, newSize);
                for(int i=oldSize; i<newSize; i++)
                    _batchItemList[i]=new SpriteBatchItem();
#if VITA
                VitaAllocate();
#endif

                EnsureArrayCapacity(Math.Min(newSize, MaxBatchSize));
            }
            var item = _batchItemList[_batchItemCount++];
            return item;
        }

        /// <summary>
        /// Resize and recreate the missing indices for the index and vertex position color buffers.
        /// </summary>
        /// <param name="numBatchItems"></param>
        private unsafe void EnsureArrayCapacity(int numBatchItems)
        {
            int neededCapacity = 6 * numBatchItems;
            if (_index != null && neededCapacity <= _index.Length)
            {
                // Short circuit out of here because we have enough capacity.
                return;
            }
            short[] newIndex = new short[6 * numBatchItems];
            int start = 0;
            if (_index != null)
            {
                _index.CopyTo(newIndex, 0);
                start = _index.Length / 6;
            }
            fixed (short* indexFixedPtr = newIndex)
            {
                var indexPtr = indexFixedPtr + (start * 6);
                for (var i = start; i < numBatchItems; i++, indexPtr += 6)
                {
                    /*
                     *  TL    TR
                     *   0----1 0,1,2,3 = index offsets for vertex indices
                     *   |   /| TL,TR,BL,BR are vertex references in SpriteBatchItem.
                     *   |  / |
                     *   | /  |
                     *   |/   |
                     *   2----3
                     *  BL    BR
                     */
                    // Triangle 1
                    *(indexPtr + 0) = (short)(i * 4);
                    *(indexPtr + 1) = (short)(i * 4 + 1);
                    *(indexPtr + 2) = (short)(i * 4 + 2);
                    // Triangle 2
                    *(indexPtr + 3) = (short)(i * 4 + 1);
                    *(indexPtr + 4) = (short)(i * 4 + 3);
                    *(indexPtr + 5) = (short)(i * 4 + 2);
                }
            }
            _index = newIndex;

#if !VITA
            _vertexArray = new VertexPositionColorTexture[4 * numBatchItems];
#endif
        }
                
        /// <summary>
        /// Sorts the batch items and then groups batch drawing into maximal allowed batch sets that do not
        /// overflow the 16 bit array indices for vertices.
        /// </summary>
        /// <param name="sortMode">The type of depth sorting desired for the rendering.</param>
        /// <param name="effect">The custom effect to apply to the drawn geometry</param>
        public unsafe void DrawBatch(SpriteSortMode sortMode, Effect effect)
		{
            if (effect != null && effect.IsDisposed)
                throw new ObjectDisposedException("effect");

			// nothing to do
            if (_batchItemCount == 0)
				return;
			
#if !VITA
			// sort the batch items
			switch ( sortMode )
			{
			case SpriteSortMode.Texture :                
			case SpriteSortMode.FrontToBack :
			case SpriteSortMode.BackToFront :
                Array.Sort(_batchItemList, 0, _batchItemCount);
				break;
			}
#endif

            // Determine how many iterations through the drawing code we need to make
            int batchIndex = 0;
            int batchCount = _batchItemCount;

            
            unchecked
            {
                _device._graphicsMetrics._spriteCount += batchCount;
            }

#if VITA
            // run65: ~0.1 ms per GPU draw call, up to 195 per frame. The chunk's vertices go to the GPU
            // in one upload and each texture run draws a range of a static index buffer: vitaGL then
            // neither scans nor copies indices and vertices per call, and nothing gets pinned.
            if (_indexBuffer == null || _indexBuffer.IndexCount < _index.Length)
            {
                _indexBuffer?.Dispose();
                _indexBuffer = new IndexBuffer(_device, IndexElementSize.SixteenBits, _index.Length, BufferUsage.WriteOnly);
                _indexBuffer.SetData(_index);
            }
            // The keys sorted in C, which also copies the vertices into that order; unsorted modes upload the
            // vertices as the items wrote them
            VitaFrameStats.Count(VitaFrameStats.SpritesSlot, batchCount, "batchSprites");
            VertexPositionColorTexture* vertices = _vitaVertices;
            int* order = null;
            if (sortMode == SpriteSortMode.Texture || sortMode == SpriteSortMode.FrontToBack || sortMode == SpriteSortMode.BackToFront)
            {
                long sortStart = VitaFrameStats.TimeEnter(VitaFrameStats.SortSlot);
                if (VitaSpriteSort(_vitaKeys, batchCount, _vitaVertices, _vitaSorted, _vitaOrder) != 0)
                    throw new OutOfMemoryException("mgvita_sprite_sort");
                vertices = _vitaSorted;
                order = _vitaOrder;
                VitaFrameStats.TimeExit(VitaFrameStats.SortSlot, sortStart, "batchSort");
            }
            while (batchCount > 0)
            {
                int numBatchesToProcess = Math.Min(batchCount, MaxBatchSize);
                _device.VitaSetSpriteVertices(vertices + 4 * batchIndex, numBatchesToProcess * 4);

                // Draw each run of sprites with the same texture
                int runStart = 0;
                Texture2D tex = _batchItemList[order != null ? order[batchIndex] : batchIndex].Texture;
                for (int i = 1; i <= numBatchesToProcess; i++)
                {
                    var next = i < numBatchesToProcess ? _batchItemList[order != null ? order[batchIndex + i] : batchIndex + i].Texture : null;
                    if (i < numBatchesToProcess && ReferenceEquals(next, tex))
                        continue;
                    DrawSprites(runStart, i - runStart, effect, tex);
                    runStart = i;
                    tex = next;
                }

                batchIndex += numBatchesToProcess;
                batchCount -= numBatchesToProcess;
            }
            // Release the textures.
            for (int i = 0; i < _batchItemCount; i++)
                _batchItemList[i].Texture = null;
#else
            // Iterate through the batches, doing short.MaxValue sets of vertices only.
            while(batchCount > 0)
            {
                // setup the vertexArray array
                var startIndex = 0;
                var index = 0;
                Texture2D tex = null;

                int numBatchesToProcess = batchCount;
                if (numBatchesToProcess > MaxBatchSize)
                {
                    numBatchesToProcess = MaxBatchSize;
                }
                // Avoid the array checking overhead by using pointer indexing!
                fixed (VertexPositionColorTexture* vertexArrayFixedPtr = _vertexArray)
                {
                    var vertexArrayPtr = vertexArrayFixedPtr;

                    // Draw the batches
                    for (int i = 0; i < numBatchesToProcess; i++, batchIndex++, index += 4, vertexArrayPtr += 4)
                    {
                        SpriteBatchItem item = _batchItemList[batchIndex];
                        // if the texture changed, we need to flush and bind the new texture
                        var shouldFlush = !ReferenceEquals(item.Texture, tex);
                        if (shouldFlush)
                        {
                            FlushVertexArray(startIndex, index, effect, tex);

                            tex = item.Texture;
                            startIndex = index = 0;
                            vertexArrayPtr = vertexArrayFixedPtr;
                            _device.Textures[0] = tex;
                        }

                        // store the SpriteBatchItem data in our vertexArray
                        *(vertexArrayPtr+0) = item.vertexTL;
                        *(vertexArrayPtr+1) = item.vertexTR;
                        *(vertexArrayPtr+2) = item.vertexBL;
                        *(vertexArrayPtr+3) = item.vertexBR;

                        // Release the texture.
                        item.Texture = null;
                    }
                }
                // flush the remaining vertexArray data
                FlushVertexArray(startIndex, index, effect, tex);
                // Update our batch count to continue the process of culling down
                // large batches
                batchCount -= numBatchesToProcess;
            }
#endif
            // return items to the pool.  
            _batchItemCount = 0;
		}

#if VITA
        private IndexBuffer _indexBuffer;

        public void Dispose()
        {
            _indexBuffer?.Dispose();
            _indexBuffer = null;
            // The items keep pointers into these: the batcher isn't used after Dispose
            NativeMemory.Free(_vitaKeys);
            NativeMemory.Free(_vitaVertices);
            NativeMemory.Free(_vitaSorted);
            NativeMemory.Free(_vitaOrder);
            _vitaKeys = null;
            _vitaVertices = _vitaSorted = null;
            _vitaOrder = null;
        }

        // Draws `count` sprites from `first` of the vertices VitaSetSpriteVertices uploaded
        private void DrawSprites(int first, int count, Effect effect, Texture texture)
        {
            long flushStart = VitaFrameStats.TimeEnter(VitaFrameStats.FlushSlot);
            VitaFrameStats.CountTextureRun(texture);
            _device.Textures[0] = texture;
            if (effect != null)
            {
                foreach (var pass in effect.CurrentTechnique.Passes)
                {
                    pass.Apply();

                    // Whatever happens in pass.Apply, make sure the texture being drawn
                    // ends up in Textures[0].
                    _device.Textures[0] = texture;
                    _device.VitaDrawSprites(_indexBuffer, first, count);
                }
            }
            else
                _device.VitaDrawSprites(_indexBuffer, first, count);
            VitaFrameStats.TimeExit(VitaFrameStats.FlushSlot, flushStart, "batchFlush");
        }
#endif

        /// <summary>
        /// Sends the triangle list to the graphics device. Here is where the actual drawing starts.
        /// </summary>
        /// <param name="start">Start index of vertices to draw. Not used except to compute the count of vertices to draw.</param>
        /// <param name="end">End index of vertices to draw. Not used except to compute the count of vertices to draw.</param>
        /// <param name="effect">The custom effect to apply to the geometry</param>
        /// <param name="texture">The texture to draw.</param>
        private void FlushVertexArray(int start, int end, Effect effect, Texture texture)
        {
            if (start == end)
                return;
#if VITA
            long flushStart = VitaFrameStats.TimeEnter(VitaFrameStats.FlushSlot);
#endif

            var vertexCount = end - start;

            // If the effect is not null, then apply each pass and render the geometry
            if (effect != null)
            {
                var passes = effect.CurrentTechnique.Passes;
                foreach (var pass in passes)
                {
                    pass.Apply();

                    // Whatever happens in pass.Apply, make sure the texture being drawn
                    // ends up in Textures[0].
                    _device.Textures[0] = texture;

                    _device.DrawUserIndexedPrimitives(
                        PrimitiveType.TriangleList,
                        _vertexArray,
                        0,
                        vertexCount,
                        _index,
                        0,
                        (vertexCount / 4) * 2,
                        VertexPositionColorTexture.VertexDeclaration);
                }
            }
            else
            {
                // If no custom effect is defined, then simply render.
                _device.DrawUserIndexedPrimitives(
                    PrimitiveType.TriangleList,
                    _vertexArray,
                    0,
                    vertexCount,
                    _index,
                    0,
                    (vertexCount / 4) * 2,
                    VertexPositionColorTexture.VertexDeclaration);
            }
#if VITA
            VitaFrameStats.TimeExit(VitaFrameStats.FlushSlot, flushStart, "batchFlush");
#endif
        }

	}
}
