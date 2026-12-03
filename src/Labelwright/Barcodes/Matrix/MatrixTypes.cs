#nullable enable
using System;

namespace Labelwright.Barcodes;

internal sealed class RectMatrixSymbol
{
    public int Width;
    public int Height;
    public int RowHeightModules = 1;
    private readonly bool[] modules;

    public RectMatrixSymbol()
    {
        modules = Array.Empty<bool>();
    }

    public RectMatrixSymbol(int width, int height, bool[] modules)
    {
        if (width <= 0 || height <= 0 || modules.Length != width * height)
        {
            this.modules = Array.Empty<bool>();
            return;
        }

        Width = width;
        Height = height;
        this.modules = modules;
    }

    public bool Get(int x, int y)
    {
        if (x < 0 || y < 0 || x >= Width || y >= Height)
        {
            return false;
        }

        return modules[y * Width + x];
    }

    public static RectMatrixSymbol Empty()
    {
        return new RectMatrixSymbol();
    }
}

internal static class GaloisFieldRs
{
    public sealed class Field
    {
        private readonly int size;
        private readonly int[] exp;
        private readonly int[] log;

        public Field(int primitivePolynomial, int size)
        {
            this.size = size;
            exp = new int[size * 2];
            log = new int[size];
            int value = 1;
            for (int i = 0; i < size - 1; i++)
            {
                exp[i] = value;
                log[value] = i;
                value <<= 1;
                if (value >= size)
                {
                    value ^= primitivePolynomial;
                }
            }

            for (int i = size - 1; i < size * 2; i++)
            {
                exp[i] = exp[i - (size - 1)];
            }
        }

        public int Multiply(int a, int b)
        {
            if (a == 0 || b == 0)
            {
                return 0;
            }

            return exp[log[a] + log[b]];
        }

        public int Power(int exponent)
        {
            return exp[exponent % (size - 1)];
        }

        public int[] Generator(int degree, int firstRoot)
        {
            var coefficients = new int[degree + 1];
            coefficients[0] = 1;
            for (int i = 0; i < degree; i++)
            {
                int root = Power(firstRoot + i);
                for (int j = i + 1; j >= 1; j--)
                {
                    coefficients[j] = coefficients[j - 1] ^ Multiply(coefficients[j], root);
                }

                coefficients[0] = Multiply(coefficients[0], root);
            }

            var result = new int[degree + 1];
            for (int i = 0; i <= degree; i++)
            {
                result[i] = coefficients[degree - i];
            }

            return result;
        }

        public int[] Remainder(int[] data, int count, int[] generator)
        {
            int degree = generator.Length - 1;
            var remainder = new int[degree];
            for (int i = 0; i < count; i++)
            {
                int factor = data[i] ^ remainder[0];
                Array.Copy(remainder, 1, remainder, 0, degree - 1);
                remainder[degree - 1] = 0;
                if (factor != 0)
                {
                    for (int j = 0; j < degree; j++)
                    {
                        remainder[j] ^= Multiply(generator[j + 1], factor);
                    }
                }
            }

            return remainder;
        }
    }
}
