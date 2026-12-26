for n in ${@:-k44 rs8 rail tool marker akm}; do python3 g_$n.py | tail -1 || exit 1; done
